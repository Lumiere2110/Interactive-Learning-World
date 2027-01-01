using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Math.Sets
{
    /// <summary>同じ関係モデルから順序対・行列・グラフを投影する。最終確認は関係の入力のみ。</summary>
    public sealed class GuidedRelationAdapter : GuidedPilotAdapter<GuidedRelationScenario,GuidedRelationState>
    {
        private readonly GuidedRelationSource relation;
        public GuidedRelationAdapter(GuidedRelationContent content):this(new GuidedRelationSource(content)){}
        private GuidedRelationAdapter(GuidedRelationSource source):base(source){relation=source;}

        private static string Pair(Universe s,OrderedPair p)=>"("+s.LabelOf(p.First)+","+s.LabelOf(p.Second)+")";
        private static string Pairs(BinaryRelation r)=>"{"+string.Join(", ",r.Pairs.Select(p=>Pair(r.Carrier,p)))+"}";
        protected override void DrawModel(LearningRenderContext c,GuidedRelationState state,int position,bool mask,Dictionary<string,RectTransform> focus)
        {
            UiKit.Height(c.Model,UiKit.Pick(430f,360f));
            var result=state.Result;
            var r=position>0 && position<=result.TransitiveSteps.Count?result.TransitiveSteps[position-1].After:result.Relation;
            var labels=Label(c.Model,"SetLabels","A = "+r.Carrier+"    R = "+Pairs(r),20);
            focus["labels"]=labels.rectTransform;
            var row=UiKit.Row(c.Model,"RelationProjections",UiKit.Pick(225,162));
            var n=r.Size; float cell=UiKit.Pick(28f,19f);
            var matrix=UiKit.Grid(row,"RelationMatrix",new Vector2(cell,cell),n+1,2);
            Label(matrix.transform,"Corner","R",16);
            foreach(var l in r.Carrier.Labels)Label(matrix.transform,"Col",l,16);
            var checks=new Dictionary<(int,int),string>();
            RelationProperty? property=null;
            if(!mask && (c.Frame.Phase==LearningPhase.Reveal || c.Frame.Phase==LearningPhase.Remedy))
            {
                var id=c.Frame.StepId;
                if(id.Contains("reflexive"))property=RelationProperty.Reflexive;
                else if(id.Contains("antisymmetric"))property=RelationProperty.Antisymmetric;
                else if(id.Contains("symmetric"))property=RelationProperty.Symmetric;
                else if(id.Contains("transitive"))property=RelationProperty.Transitive;
                if(property.HasValue)
                {
                    var counter=GuidedRelationAssessment.Property(result,property.Value).Counterexample;
                    if(counter!=null)
                    {
                        foreach(var p in counter.Present) checks[(p.First,p.Second)]="反例";
                        foreach(var p in counter.Missing) checks[(p.First,p.Second)]="欠落";
                    }
                }
            }
            for(int a=0;a<n;a++)
            {
                Label(matrix.transform,"Row",r.Carrier.LabelOf(a),16);
                for(int b=0;b<n;b++)
                {
                    int x=a,y=b;
                    var button=UiKit.Button(matrix.transform,"Cell_"+a+"_"+b,r.Contains(a,b)?"1":"0",()=>
                    {
                        if(c.AllowsFreeOperation)FreeChange(c,()=>relation.TogglePair(x,y));
                    },16);
                    button.interactable=c.AllowsFreeOperation;
                    if(checks.ContainsKey((a,b))) UiKit.SetButtonColor(button,UiKit.WarningColor);
                    else if(r.Contains(a,b))UiKit.SetSelected(button,true);
                    focus["cell."+a+"."+b]=(RectTransform)button.transform;
                }
            }
            var graph=UiKit.CreateRect("DirectedGraph",row,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            DrawGraph(graph,r,checks);
            // 図と行列の色・配置は入力の表現のみ。正否判定や類は最終問題に出さない。
            if(!mask && (c.Frame.Phase==LearningPhase.Reveal||c.Frame.Phase==LearningPhase.Remedy||c.AllowsFreeOperation))
            {
                var text=string.Join("  ",GuidedRelationAssessment.CheckProperties(result).Select(p=>Name(p.Property)+":"+(p.Holds?"成立":"不成立")));
                if(checks.Count>0)text+="\n反例に関わる対："+string.Join("、",checks.Select(k=>Pair(r.Carrier,new OrderedPair(k.Key.Item1,k.Key.Item2))+" "+k.Value));
                if(position>0)text+="\nWarshall "+position+"/"+result.TransitiveSteps.Count+"：追加 "+string.Join(", ",result.TransitiveSteps[position-1].Added.Select(p=>Pair(r.Carrier,p)));
                if((state.InspectClasses || (c.Frame.Phase==LearningPhase.Remedy && c.Frame.StepId.Contains("classes"))) && result.Equivalence.IsEquivalence)text+="\n同値類 "+string.Join("、",result.Equivalence.Classes);
                Label(c.Model,"ResultSummary",text,17);
            }
        }

        private static void DrawGraph(RectTransform graph,BinaryRelation relation,Dictionary<(int,int),string> checks)
        {
            float radius=UiKit.Pick(77f,49f);
            var points=Enumerable.Range(0,relation.Size).Select(i=>
            {
                float angle=2f*Mathf.PI*i/relation.Size+Mathf.PI/2f;
                return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
            }).ToArray();
            foreach(var p in relation.Pairs.Concat(checks.Where(k=>k.Value=="欠落").Select(k=>new OrderedPair(k.Key.Item1,k.Key.Item2))).Distinct())
            {
                var a=points[p.First]; var b=points[p.Second];
                bool missing=!relation.Contains(p.First,p.Second);
                Color color=checks.ContainsKey((p.First,p.Second))?UiKit.WarningColor:UiKit.SubTextColor;
                if(p.First==p.Second)
                {
                    var pos=a+a.normalized*18f;
                    UiKit.CreateText("SelfLoop",graph,"↻",21,color,TextAnchor.MiddleCenter,new Vector2(.5f,.5f),new Vector2(.5f,.5f),pos-new Vector2(13,13),pos+new Vector2(13,13));
                    continue;
                }
                var delta=b-a; var dir=delta.normalized;
                // 双方向の辺は反対側にずらして矢印を個別に読めるようにする。
                var normal=new Vector2(-dir.y,dir.x)*(relation.Contains(p.Second,p.First)?4f:0f);
                var from=a+dir*14f+normal;var to=b-dir*16f+normal;
                var mid=(from+to)/2f;
                var line=UiKit.CreatePanel("RelationEdge",graph,new Vector2(.5f,.5f),new Vector2(.5f,.5f),
                    mid-new Vector2((to-from).magnitude/2,1),mid+new Vector2((to-from).magnitude/2,1),color);
                line.raycastTarget=false;if(missing) line.color=new Color(color.r,color.g,color.b,.25f);line.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
                var arrow=UiKit.CreateText("Arrow",graph,"▶",13,color,TextAnchor.MiddleCenter,
                    new Vector2(.5f,.5f),new Vector2(.5f,.5f),to-new Vector2(8,8),to+new Vector2(8,8));
                arrow.rectTransform.localRotation=line.rectTransform.localRotation;arrow.raycastTarget=false;
            }
            for(int i=0;i<points.Length;i++)
            {
                var point=points[i];
                var node=UiKit.CreatePanel("Vertex_"+i,graph,new Vector2(.5f,.5f),new Vector2(.5f,.5f),
                    point-new Vector2(14,14),point+new Vector2(14,14),UiKit.ButtonSelectedColor);
                UiKit.CreateText("VertexLabel",node.transform,relation.Carrier.LabelOf(i),18,UiKit.TextColor,TextAnchor.MiddleCenter,
                    Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            }
        }
        protected override string OperationLabel(LearningPhaseDefinition def,GuidedRelationState state)
        {
            var op=def.Operation;
            if(op["type"].AsString=="set-pair")
            {
                var p=op["pair"].Items;
                return "("+state.Result.Set.LabelOf((int)p[0].AsNumber)+","+state.Result.Set.LabelOf((int)p[1].AsNumber)+")を"+(op["present"].AsBoolean?"追加":"削除");
            }
            if(op["type"].AsString=="warshall-all")return "推移閉包の各段階を再生";
            if(op["type"].AsString=="inspect-classes")return "同値類を表示";
            return "関係を確かめる";
        }
        protected override void DrawFreeControls(LearningRenderContext c)
        {
            Label(c.Operations,"FreeHint","行列の任意のマスを押すと関係を変更できます。");
            Input(c.Operations,"要素数を指定（空関係へ変更）",s=>
            {
                if(!int.TryParse(s,out var n)||n<BinaryRelationLesson.MinSize||n>BinaryRelationLesson.MaxSize)return null;
                FreeChange(c,()=>relation.ResizeFree(n));return true;
            },_=>{},"集合を変更");
            Choices(c.Operations,"RelationPresets",new[]{("空関係",(Action)(()=>FreeChange(c,()=>relation.SelectScenario("empty")))),
                ("相等関係",(Action)(()=>FreeChange(c,()=>relation.SelectScenario("identity")))),
                ("連鎖",(Action)(()=>FreeChange(c,()=>relation.SelectScenario("chain"))))});
        }
        private static string Name(RelationProperty p)
        {
            switch(p){case RelationProperty.Reflexive:return "反射律";case RelationProperty.Symmetric:return "対称律";
            case RelationProperty.Antisymmetric:return "反対称律";default:return "推移律";}
        }
        protected override string DetailedHint(GuidedAssessmentDefinition assessment)=>"対角の成分、(i,j) と (j,i)、3頂点をつなぐ2本の矢印と直接の矢印に着目しよう。";
        protected override string Hint(GuidedAssessmentDefinition assessment)=>"関係行列の行・列のラベルと矢印の向きを対応させよう。性質は全ての対象の対について確認する。";
        protected override void DrawQuestion(LearningRenderContext c,GuidedRelationState state,GuidedAssessmentDefinition a,Action<bool> submit)
        {
            var r=state.Result;
            switch(a.EvaluatorId)
            {
                case "relation.element-count":
                    Input(c.Assessment,"集合 A の要素数を入力",s=>int.TryParse(s,out var n)?(bool?)GuidedRelationAssessment.GradeElementCount(r,n):null,submit);break;
                case "relation.properties":case "relation.symmetric-antisymmetric":
                    var all=a.EvaluatorId=="relation.properties";
                    var options=all?GuidedRelationAssessment.Properties.ToArray():new[]{RelationProperty.Symmetric,RelationProperty.Antisymmetric};
                    Input(c.Assessment,"成立する性質をすべて番号で入力（空白区切り、該当なしは「なし」）\n"+string.Join("  ",options.Select((p,i)=>(i+1)+"."+Name(p))),s=>
                    {
                        var list=new List<RelationProperty>();
                        if(s!="なし")
                        {
                            var tokens=s.Split(new[]{' ',',','、'},StringSplitOptions.RemoveEmptyEntries);
                            if(tokens.Length==0)return null;
                            foreach(var token in tokens)
                            {if(!int.TryParse(token,out var i)||i<1||i>options.Length||list.Contains(options[i-1]))return null;list.Add(options[i-1]);}
                        }
                        return all?GuidedRelationAssessment.GradeProperties(r,list):GuidedRelationAssessment.GradeSymmetryPair(r,list);
                    },submit);break;
                case "relation.transitive-additions":
                    Input(c.Assessment,"推移閉包に追加する対を入力（各対はカンマ、対の間は ; で区切る。該当なしは「なし」）",s=>
                    {
                        var pairs=new List<OrderedPair>();
                        if(s!="なし")foreach(var token in s.Split(';')){var v=token.Split(','); if(v.Length!=2)return null;
                            int x=r.Set.IndexOf(v[0].Trim()),y=r.Set.IndexOf(v[1].Trim());if(x<0||y<0)return null;
                            var p=new OrderedPair(x,y);if(pairs.Contains(p))return null;pairs.Add(p);}
                        return GuidedRelationAssessment.GradeTransitiveAdditions(r,pairs);
                    },submit);break;
                case "relation.partition":
                    Input(c.Assessment,"同値でなければ「非同値」、同値なら類を ; で区切る（各類の要素はカンマ、類の間は ; で区切る）",s=>
                    {
                        if(s=="非同値")return GuidedRelationAssessment.GradePartition(r,false,null);
                        var groups=new List<FiniteSet>();
                        foreach(var token in s.Split(';')){var labels=token.Split(',').Select(x=>x.Trim()).ToArray();
                            if(labels.Any(x=>r.Set.IndexOf(x)<0)||labels.Distinct().Count()!=labels.Length)return null;
                            groups.Add(FiniteSet.OfLabels(r.Set,labels));}
                        return GuidedRelationAssessment.GradePartition(r,true,groups);
                    },submit);break;
                default:
                    string prompt=a.EvaluatorId=="relation.contains-reverse"?"(2,1) は関係に含まれるか。":
                        a.EvaluatorId=="relation.is-equivalence"?"同値関係か。":
                        a.EvaluatorId=="relation.reflexive"?"反射律は成立するか。":
                        a.EvaluatorId=="relation.symmetric"?"対称律は成立するか。":
                        a.EvaluatorId=="relation.antisymmetric"?"反対称律は成立するか。":"推移律は成立するか。";
                    Label(c.Assessment,"BooleanPrompt",prompt);
                    Choices(c.Assessment,"Boolean",new[]{("はい",(Action)(()=>submit(GuidedRelationAssessment.GradeBoolean(r,a.EvaluatorId,true)))),
                        ("いいえ",(Action)(()=>submit(GuidedRelationAssessment.GradeBoolean(r,a.EvaluatorId,false))))});
                    break;
            }
        }
    }
}
