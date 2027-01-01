using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Visualization.Graph;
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
            // 回答中は元の問題を表示する。閉包途中の関係を元の性質の判定結果と混ぜない。
            bool check=c.Frame.Phase==LearningPhase.Check && !c.AllowsFreeOperation;
            if(mask || check)position=0;
            var r=position>0 && position<=result.TransitiveSteps.Count?result.TransitiveSteps[position-1].After:result.Relation;
            var id=c.Frame.StepId;
            bool explain=!mask && !check && (c.Frame.Phase==LearningPhase.Reveal ||
                c.Frame.Phase==LearningPhase.Remedy || c.AllowsFreeOperation);
            var property=explain?FocusProperty(id):null;
            // 「対称でない ⇒ 反対称」を否定するには反対称律の具体的反例を強調。
            if(explain && id=="relation.not-symmetric")property=RelationProperty.Antisymmetric;
            if(explain && !property.HasValue && (id.Contains("not-symmetric") || id.Contains("equivalence") ||
                id=="relation.final.properties" || (id.Contains("closure") && position==0)))
                property=GuidedRelationAssessment.CheckProperties(result)
                    .Where(p=>!p.Holds && (!id.Contains("equivalence") || p.Property!=RelationProperty.Antisymmetric)
                        && (!id.Contains("closure") || p.Property==RelationProperty.Transitive))
                    .Select(p=>(RelationProperty?)p.Property).FirstOrDefault();
            var view=new RelationViewState{Focus=property,ShowSatisfiedWitnesses=explain};
            if(position>0 && !mask)
            {
                view.Mode=RelationViewMode.Closure;view.Step=position-1;
            }
            else if(explain && (state.InspectClasses || (c.Frame.Phase==LearningPhase.Remedy && id.Contains("classes")))
                && result.Equivalence.IsEquivalence)
                view.Mode=RelationViewMode.Equivalence;

            // 既存の図マッパーの辺スタイルを行列・順序対にも共用する。
            var projection=RelationGraphMapper.Map(result,view);
            var edges=projection.Model.Edges.ToDictionary(e=>(e.From,e.To));
            var labels=Label(c.Model,"SetLabels","A = "+r.Carrier+"    R = "+Pairs(r),20);
            focus["labels"]=labels.rectTransform;
            var row=UiKit.Row(c.Model,"RelationProjections",UiKit.Pick(225,162));
            var n=r.Size;float cell=UiKit.Pick(28f,19f);
            var matrix=UiKit.Grid(row,"RelationMatrix",new Vector2(cell,cell),n+1,2);
            Label(matrix.transform,"Corner","R",16);
            foreach(var l in r.Carrier.Labels)Label(matrix.transform,"Col",l,16);
            for(int a=0;a<n;a++)
            {
                Label(matrix.transform,"Row",r.Carrier.LabelOf(a),16);
                for(int b=0;b<n;b++)
                {
                    int x=a,y=b;
                    edges.TryGetValue((a,b),out var edge);
                    var button=UiKit.Button(matrix.transform,"Cell_"+a+"_"+b,r.Contains(a,b)?"1":"0",()=>
                    {
                        if(c.AllowsFreeOperation)FreeChange(c,()=>relation.TogglePair(x,y));
                    },16);
                    button.interactable=c.AllowsFreeOperation;
                    // 学習中の無効ボタンでも辺の色を暗くしない。
                    if(!button.interactable){var colors=button.colors;colors.disabledColor=Color.white;button.colors=colors;}
                    if(edge!=null && edge.Style!=EdgeStyle.Normal)UiKit.SetButtonColor(button,EdgeColor(edge.Style));
                    else if(r.Contains(a,b))UiKit.SetSelected(button,true);
                    focus["cell."+a+"."+b]=(RectTransform)button.transform;
                }
            }
            var graph=UiKit.CreateRect("DirectedGraph",row,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            DrawGraph(graph,projection.Model);
            if(!mask && !check && (explain || position>0))
            {
                var text=new List<string>();
                if(position>0)
                {
                    var step=result.TransitiveSteps[position-1];
                    text.Add("Warshall "+position+"/"+result.TransitiveSteps.Count+"：中継点 "+r.Carrier.LabelOf(step.Via)
                        +"。今回追加 "+(step.Added.Count==0?"なし":string.Join("、",step.Added.Select(p=>Pair(r.Carrier,p)))));
                }
                else if(property.HasValue)
                {
                    var test=GuidedRelationAssessment.Property(result,property.Value);
                    text.Add(Name(property.Value)+"："+(test.Holds?"成立":"不成立")+"　"+Formula(property.Value));
                }
                if(position==0 && (c.AllowsFreeOperation || id=="relation.identity" || id=="relation.not-symmetric" ||
                    id=="relation.final.properties" || id.Contains("equivalence")))
                {
                    var properties=GuidedRelationAssessment.CheckProperties(result);
                    if(id=="relation.identity" || id=="relation.not-symmetric")
                        properties=properties.Where(p=>p.Property==RelationProperty.Symmetric || p.Property==RelationProperty.Antisymmetric).ToArray();
                    else if(id.Contains("equivalence"))
                        properties=properties.Where(p=>p.Property!=RelationProperty.Antisymmetric).ToArray();
                    text.Add(string.Join("　",properties.Select(p=>Name(p.Property)+":"+(p.Holds?"成立":"不成立"))));
                }
                if(view.Mode==RelationViewMode.Equivalence)
                    text.Add("同値類 "+string.Join("、",result.Equivalence.Classes));
                var changed=projection.Model.Edges.Where(e=>e.Style!=EdgeStyle.Normal)
                    .Select(e=>Pair(r.Carrier,new OrderedPair(e.From,e.To))+" "+EdgeMeaning(e.Style)).ToArray();
                if(changed.Length>0)text.Add(string.Join("、",changed));
                if(projection.Caption!=null)text.Add(projection.Caption);
                if(text.Count>0)Label(c.Model,"ResultSummary",string.Join("\n",text),17);
            }
        }

        private static RelationProperty? FocusProperty(string id)
        {
            if(id.Contains("reflexive"))return RelationProperty.Reflexive;
            if(id.Contains("antisymmetric"))return RelationProperty.Antisymmetric;
            if(id.Contains("symmetric") && !id.Contains("not-symmetric"))return RelationProperty.Symmetric;
            if(id.Contains("transitive"))return RelationProperty.Transitive;
            return null;
        }
        private static string Formula(RelationProperty p)
        {
            switch(p)
            {
                case RelationProperty.Reflexive:return "∀a∈A: (a,a)∈R";
                case RelationProperty.Symmetric:return "(a,b)∈R ⇒ (b,a)∈R";
                case RelationProperty.Antisymmetric:return "(a,b),(b,a)∈R ⇒ a=b";
                default:return "(a,b),(b,c)∈R ⇒ (a,c)∈R";
            }
        }
        private static Color EdgeColor(EdgeStyle style)
        {
            switch(style)
            {
                case EdgeStyle.Missing:case EdgeStyle.Violation:return new Color(.92f,.30f,.30f);
                case EdgeStyle.Added:return new Color(.20f,.76f,.43f);
                case EdgeStyle.NewlyAdded:case EdgeStyle.Checked:return new Color(.95f,.75f,.18f);
                default:return UiKit.ButtonSelectedColor;
            }
        }
        private static string EdgeMeaning(EdgeStyle style)
        {
            switch(style)
            {
                case EdgeStyle.Missing:return "欠落";
                case EdgeStyle.Violation:return "反例";
                case EdgeStyle.Added:return "以前に追加";
                case EdgeStyle.NewlyAdded:return "今回追加";
                case EdgeStyle.Checked:return "確認対象";
                default:return "";
            }
        }
        private static void DrawGraph(RectTransform graph,GraphModel model)
        {
            float radius=UiKit.Pick(77f,49f);
            var extent=Mathf.Max(RelationGraphMapper.CircleRadius,model.Nodes.Max(n=>Mathf.Max(Mathf.Abs(n.Position.x),Mathf.Abs(n.Position.y))));
            var points=model.Nodes.Select(n=>new Vector2(n.Position.x,n.Position.y)*radius/extent).ToArray();
            foreach(var edge in model.Edges)
            {
                var a=points[edge.From];var b=points[edge.To];
                bool missing=edge.Style==EdgeStyle.Missing;
                Color color=EdgeColor(edge.Style);
                if(edge.IsLoop)
                {
                    var pos=a+(a.sqrMagnitude>.01f?a.normalized:Vector2.up)*18f;
                    // 円弧と矢じりを描画し、同梱フォントにない自己ループ記号は使用しない。
                    const int segments=12;
                    for(int k=0;k<segments;k++)
                    {
                        if(missing && k%2==1)continue;
                        float u=2f*Mathf.PI*k/segments,v=2f*Mathf.PI*(k+1)/segments;
                        var lo=pos+new Vector2(Mathf.Cos(u),Mathf.Sin(u))*10f;
                        var hi=pos+new Vector2(Mathf.Cos(v),Mathf.Sin(v))*10f;
                        var mid=(lo+hi)/2f;var d=hi-lo;
                        var line=UiKit.CreatePanel(missing?"MissingLoop":"SelfLoop",graph,new Vector2(.5f,.5f),new Vector2(.5f,.5f),
                            mid-new Vector2(d.magnitude/2,1),mid+new Vector2(d.magnitude/2,1),color);
                        line.raycastTarget=false;line.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
                    }
                    var tip=pos+Vector2.up*10f;
                    UiKit.CreateText("LoopArrow",graph,"▶",13,color,TextAnchor.MiddleCenter,new Vector2(.5f,.5f),new Vector2(.5f,.5f),tip-new Vector2(8,8),tip+new Vector2(8,8)).raycastTarget=false;
                    continue;
                }
                var dir=(b-a).normalized;
                var normal=new Vector2(-dir.y,dir.x)*(model.HasEdge(edge.To,edge.From)?4f:0f);
                var from=a+dir*14f+normal;var to=b-dir*16f+normal;
                float angle=Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg;
                // 欠落対には実線を使用しない。0の行列セルと対応する破線。
                var parts=missing?5:1;
                for(int i=0;i<parts;i++)
                {
                    var lo=Vector2.Lerp(from,to,(float)i/parts);
                    var hi=Vector2.Lerp(from,to,(i+(missing ? .55f : 1f))/parts);
                    var mid=(lo+hi)/2f;
                    var line=UiKit.CreatePanel(missing?"MissingEdge":"RelationEdge",graph,new Vector2(.5f,.5f),new Vector2(.5f,.5f),
                        mid-new Vector2((hi-lo).magnitude/2,1),mid+new Vector2((hi-lo).magnitude/2,1),color);
                    line.raycastTarget=false;line.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
                }
                var arrow=UiKit.CreateText("Arrow",graph,"▶",13,color,TextAnchor.MiddleCenter,
                    new Vector2(.5f,.5f),new Vector2(.5f,.5f),to-new Vector2(8,8),to+new Vector2(8,8));
                arrow.rectTransform.localRotation=Quaternion.Euler(0,0,angle);arrow.raycastTarget=false;
            }
            for(int i=0;i<points.Length;i++)
            {
                var point=points[i];var vertex=model.Nodes[i];
                var node=UiKit.CreatePanel("Vertex_"+i,graph,new Vector2(.5f,.5f),new Vector2(.5f,.5f),
                    point-new Vector2(14,14),point+new Vector2(14,14),vertex.Style==NodeStyle.Highlight?UiKit.WarningColor:vertex.Color);
                UiKit.CreateText("VertexLabel",node.transform,vertex.Label,18,UiKit.TextColor,TextAnchor.MiddleCenter,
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
        protected override string Hint(GuidedAssessmentDefinition assessment)
        {
            switch(assessment.EvaluatorId)
            {
                case "relation.element-count":return "Aに書かれた異なる頂点の数を数えよう。";
                case "relation.contains-reverse":return "順序対は第1成分が矢印の始点、第2成分が終点。逆向きのマスを探そう。";
                case "relation.reflexive":return "各頂点から自分自身への矢印、または行列の対角を確認しよう。";
                case "relation.symmetric":return "ある矢印に対して逆向きもあるか調べよう。";
                case "relation.antisymmetric":return "異なる2頂点間の両向きの矢印がないか探そう。";
                case "relation.transitive":case "relation.transitive-additions":return "2本の矢印で到達できる先に、直接の矢印があるか調べよう。";
                case "relation.is-equivalence":case "relation.partition":return "反射律・対称律・推移律を独立に確かめよう。";
                default:return "対称律と反対称律は別の条件。対称でないだけでは反対称とはいえない。";
            }
        }
        protected override string DetailedHint(GuidedAssessmentDefinition assessment)
        {
            switch(assessment.EvaluatorId)
            {
                case "relation.element-count":return "順序対の個数ではなく、集合Aの要素を重複なく数える。";
                case "relation.contains-reverse":return "(a,b) と (b,a) の行・列が交換されることに注意。";
                case "relation.reflexive":return Formula(RelationProperty.Reflexive)+"。対角以外の1は条件に影響しない。";
                case "relation.symmetric":return Formula(RelationProperty.Symmetric)+"。行列を対角線で折り返して比較。";
                case "relation.antisymmetric":return Formula(RelationProperty.Antisymmetric)+"。自己ループは違反ではない。";
                case "relation.transitive":case "relation.transitive-additions":return Formula(RelationProperty.Transitive)+"。閉包では既存の対ではなく不足する対を記録する。";
                case "relation.is-equivalence":case "relation.partition":return "3性質すべて成立して初めて類を作れる。各頂点はちょうど1つの類に属する。";
                default:return "相等関係では対称律と反対称律が同時に成立する。異なる頂点の両方向と片方向を別々に確認する。";
            }
        }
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
