using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using UnityEngine;

namespace ILW.Lab.Runtime
{
    public sealed class GuidedBubbleAdapter : GuidedPilotAdapter<GuidedBubbleScenario,GuidedBubbleState>
    {
        private readonly AlgorithmContent content;
        private readonly Func<string,CCode> code;
        private readonly GuidedBubbleSource bubble;
        private TracePlayer player;
        public GuidedBubbleAdapter(AlgorithmContent content,Func<string,CCode> code):this(content,code,new GuidedBubbleSource(GuidedBubbleContent.Parse(content))){}
        private GuidedBubbleAdapter(AlgorithmContent content,Func<string,CCode> code,GuidedBubbleSource source):base(source)
        {this.content=content;this.code=code;bubble=source;}
        protected override void AnimationStarted(GuidedBubbleState state,int from,int to)
        {player=new TracePlayer(state.Scenario.Trace);player.JumpTo(from);}
        protected override int AdvanceVisual(int from,int to)
        {
            if(player==null||from>=to)return to;
            player.StepForward();return System.Math.Min(player.Position,to);
        }
        protected override void DrawModel(LearningRenderContext c,GuidedBubbleState state,int position,bool mask,Dictionary<string,RectTransform> focus)
        {
            UiKit.Height(c.Model,UiKit.Pick(420f,340f));
            var s=state.Scenario;var a=c.Frame.AssessmentRef==null?null:Source.Definition.Assessments[c.Frame.AssessmentRef];
            bool next=mask&&a?.EvaluatorId=="bubble.next";
            if(mask)position=next?s.FocusPosition-1:0;
            else if(c.Frame.Phase==LearningPhase.Remedy)position=s.FocusPosition;
            var array=s.Trace.StateAt(position);var ids=s.Origins.OriginsAt(position);
            var e=mask?null:s.Trace.EventAt(position);
            Label(c.Model,"Variant",s.Variant=="basic"?"基本形 basic":"早期終了形 early",22);
            var row=UiKit.Row(c.Model,"Array",UiKit.Pick(84,62));
            for(int i=0;i<array.Count;i++)
            {
                var panel=UiKit.CreatePanel("ArrayCell_"+i,row,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,
                    !mask && array.IsFixed(i)?new Color(.13f,.36f,.21f):UiKit.ButtonColor);
                UiKit.CreateText("ArrayValue",panel.transform,array[i]+" (#"+ids[i]+")\n位置 "+i,19,UiKit.TextColor,TextAnchor.MiddleCenter,
                    Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
                if(next&&(i==s.FocusEvent.A||i==s.FocusEvent.B))
                    UiKit.SetWrapped(Label(c.Model,"InputIndex"+i,"比較位置："+i,16),"比較位置："+i);
                var target=c.Frame.Phase==LearningPhase.Act&&(c.Frame.PendingConditions&LearningCondition.AcceptedOperation)!=0?s.FocusEvent:e;
                if(!mask&&target!=null&&(target.Kind==EventKind.Compare||target.Kind==EventKind.Swap)&&(target.A==i||target.B==i))panel.color=UiKit.ButtonSelectedColor;
            }
            if(mask)return; // コード行・交換/比較結果・確定位置・元IDの答えは隠す。
            var count=s.Trace.CountersAt(position);
            Label(c.Model,"Counters","比較 "+count.Comparisons+"回 ／ 交換 "+count.Swaps+"回  記録 "+position+"/"+s.Trace.Length,20);
            if(e!=null)
            {
                Label(c.Model,"Event",e.Kind.ToString()+" — "+(e.TextKey!=null&&content.Texts.ContainsKey(e.TextKey)?content.Text(e.TextKey,e.TextArgs):"記録された処理"),18);
                Label(c.Model,"Variables",AlgoLessonPanel.VariableText(e,array,"a"),17);
                var script=code(content.Variant(s.Variant).CodeFile);
                var mark=e.LineId==null?null:script?.Mark(e.LineId);
                if(mark!=null&&mark.Line>=0&&mark.Line<script.Lines.Count)
                    Label(c.Model,"CodeLine","C "+(mark.Line+1)+"行："+script.Lines[mark.Line],17);
            }
            if(c.Frame.StepId=="bubble.cost"||c.Frame.StepId=="bubble.early"||c.AllowsFreeOperation)
            {
                var basic=content.Variant("basic").Complexity;
                var early=content.Variant("early").Complexity;
                Label(c.Model,"Complexity","最良：基本形 "+basic.Best+" ／ 早期終了形 "+early.Best,18);
                // 結果を開示する段階だけ、完全に同じ入力から既存エンジンの回数を比較。
                if(c.Frame.Phase==LearningPhase.Reveal||c.AllowsFreeOperation)
                {
                    var b=s.CompareVariant("basic");var f=s.CompareVariant("early");
                    Label(c.Model,"VariantComparison","同じ入力の全回数：基本形 比較"+b.Comparisons+"・交換"+b.Swaps+
                        " ／ 早期終了形 比較"+f.Comparisons+"・交換"+f.Swaps,17);
                }
            }
        }
        protected override string OperationLabel(LearningPhaseDefinition definition,GuidedBubbleState state)=>"記録の対象処理まで再生";
        protected override string DetailedHint(GuidedAssessmentDefinition a)=>"比較回数と交換回数は別。交換は左の値が右より大きいときだけ。元IDを値と一緒に移動させよう。";
        protected override string Hint(GuidedAssessmentDefinition a)=>"隣接する2要素だけを比較する。値が等しいときに交換しないことと、パスが終わった位置を区別しよう。";
        protected override void DrawFreeControls(LearningRenderContext c)
        {
            Choices(c.Operations,"FreeTrace",new[]{("最初",(Action)(()=>FreeChange(c,()=>bubble.SeekFree(0)))),
                ("1歩戻る",(Action)(()=>FreeChange(c,()=>bubble.SeekFree(System.Math.Max(0,bubble.Current.Position-1))))),
                ("1歩進む",(Action)(()=>FreeChange(c,()=>bubble.SeekFree(System.Math.Min(bubble.Current.Scenario.Trace.Length,bubble.Current.Position+1))))),
                ("最後",(Action)(()=>FreeChange(c,()=>bubble.SeekFree(bubble.Current.Scenario.Trace.Length))))});
            Input(c.Operations,"配列を入力（整数、カンマ区切り）",s=>
            {
                var n=Numbers(s);if(n==null||n.Length<content.MinSize||n.Length>content.MaxSize)return null;
                FreeChange(c,()=>bubble.SetFreeInput(bubble.Current.Scenario.Variant,n,content.MinSize,content.MaxSize));return true;
            },_=>{},"配列を変更");
            Choices(c.Operations,"FreeCases",new[]{("基本形",(Action)(()=>FreeChange(c,()=>bubble.SetFreeInput("basic",bubble.Current.Scenario.Input,content.MinSize,content.MaxSize)))),
                ("早期終了形",(Action)(()=>FreeChange(c,()=>bubble.SetFreeInput("early",bubble.Current.Scenario.Input,content.MinSize,content.MaxSize)))),
                ("同じ値を含む",(Action)(()=>FreeChange(c,()=>bubble.SelectScenario("stable"))))});
        }
        protected override void DrawQuestion(LearningRenderContext c,GuidedBubbleState state,GuidedAssessmentDefinition a,Action<bool> submit)
        {
            var s=state.Scenario;
            switch(a.EvaluatorId)
            {
                case "bubble.next":
                    Label(c.Assessment,"QuestionPrompt","位置 "+s.FocusEvent.A+" と "+s.FocusEvent.B+" を比較すると、交換するか。");
                    Choices(c.Assessment,"SwapChoice",new[]{("交換する",(Action)(()=>submit(s.GradeSwap(true)))),("交換しない",(Action)(()=>submit(s.GradeSwap(false))))});break;
                case "bubble.fixed-index":
                    Input(c.Assessment,"最初に確定する位置（0始まり）",x=>int.TryParse(x,out var n)?(bool?)s.GradeFixedIndex(n):null,submit);break;
                case "bubble.counts":
                    Input(c.Assessment,"全処理の比較回数、交換回数をこの順に入力（カンマ区切り）",x=>
                    {var n=Numbers(x);return n?.Length==2?(bool?)s.GradeCounts(n[0],n[1]):null;},submit);break;
                case "bubble.origin-order":
                    Input(c.Assessment,"昇順に並べ替えた後の元ID（#の数字）の順序を左から入力",x=>
                    {var n=Numbers(x);return n!=null&&n.Length==s.Input.Count?(bool?)s.GradeOrders(n):null;},submit);break;
                default:
                    Input(c.Assessment,"対象の交換後の配列を左から入力",x=>
                    {var n=Numbers(x);return n!=null&&n.Length==s.Input.Count?(bool?)s.GradeState(n):null;},submit);break;
            }
        }
        private static int[] Numbers(string value)
        {
            var tokens=value.Split(new[]{',',' ','、'},StringSplitOptions.RemoveEmptyEntries);
            var result=new int[tokens.Length];for(int i=0;i<tokens.Length;i++)if(!int.TryParse(tokens[i],out result[i]))return null;
            return result;
        }
    }
}
