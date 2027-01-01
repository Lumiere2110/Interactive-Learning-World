using System;
using System.Collections.Generic;
using ILW.Learning.Core.Guided;
using ILW.Save;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI.Guided
{
    public interface IPilotCheckpointAdapter : ILearningSourceAdapter, ILearningCheckpointSource
    {
        bool TryLoadCheckpoint(LearningCheckpoint checkpoint);
    }

    /// <summary>共通の入出力、イベント発行、論理再生。教材の計算と採点はPure側に委譲する。</summary>
    public abstract class GuidedPilotAdapter<TScenario,TState> : IPilotCheckpointAdapter, ILearningFocusSource
        where TScenario:class where TState:class
    {
        protected readonly GuidedPilotSource<TScenario,TState> Source;
        private LearningPhaseDefinition phase;
        private LearningRenderContext context;
        private LearningFrameToken? animationToken;
        private LearningSourcePosition animationStart, animationEnd;
        private TState animationBefore, animationAfter;
        private int visualPosition, targetPosition;
        private float elapsed;
        private bool paused, disposed;
        private string hint;
        private int hintNumber;
        private string draftQuestionId, draftValue;
        private readonly Dictionary<string, string> draftMap = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> draftSelection = new HashSet<string>(StringComparer.Ordinal);
        private bool draftExplicitNone;
        protected GuidedPilotAdapter(GuidedPilotSource<TScenario,TState> source) { Source=source; }
        public LearningSourcePosition Position=>Source.Position;
        public string InputFingerprint=>Source.InputFingerprint;
        public bool TryLoadCheckpoint(LearningCheckpoint checkpoint)
        {
            if (!Source.TryLoadCheckpoint(checkpoint)) return false;
            var step=Source.Definition.StepsById[checkpoint.StepId];
            phase=checkpoint.RecoveryRef==null?step.Phases[checkpoint.PhaseIndex]:Source.Definition.Recoveries[checkpoint.RecoveryRef].Phase;
            hintNumber=checkpoint.HintNumber; hint=null;
            return true;
        }

        public bool TryEnterPhase(LearningFrame frame,LearningPhaseDefinition definition,out string reason)
        {
            if(!Source.TryPrepare(frame,definition,out reason))return false;
            phase=definition; hint=null; hintNumber=0; animationToken=null;
            return true;
        }
        public IDictionary<string,string> NarrationArguments(LearningFrame frame)=>new Dictionary<string,string>();
        public bool TryRestore(LearningSourcePosition position,out string reason)
        {
            bool ok=Source.TryRestore(position);
            reason=ok?null:"元の教材状態を復元できません。";
            animationToken=null;
            return ok;
        }
        protected static Text Label(Transform root,string name,string value,int size=20)
        {
            var label=UiKit.Label(root,name,value,size,UiKit.TextColor);
            label.supportRichText=false;
            return label;
        }
        protected static void Clear(Transform root)
        {
            for(int i=root.childCount-1;i>=0;i--)
            {
                var child=root.GetChild(i).gameObject;
                child.SetActive(false); UnityEngine.Object.Destroy(child);
            }
        }
        private Dictionary<string,RectTransform> focusTargets=new Dictionary<string,RectTransform>();
        public IReadOnlyDictionary<string,RectTransform> FocusTargets=>focusTargets;
        /// <summary>採点結果を通知する。誤答の原因が分かる教材は mistakeId を渡し、原因別の復習へつなげる。</summary>
        protected void Submit(LearningRenderContext c,bool correct,string mistakeId=null)=>EmitAnswer(c,correct,mistakeId);
        private bool Live(LearningRenderContext c)=>!disposed && context!=null && context.Frame.Token.Equals(c.Frame.Token);
        protected abstract void DrawModel(LearningRenderContext c,TState state,int position,bool mask,Dictionary<string,RectTransform> focus);
        protected abstract void DrawFreeControls(LearningRenderContext c);
        protected abstract string OperationLabel(LearningPhaseDefinition definition,TState state);
        protected abstract void DrawQuestion(LearningRenderContext c,TState state,GuidedAssessmentDefinition assessment,Action<bool> submit);
        // 誤答原因（mistakeId）を送りたい教材はこのオーバーロードをオーバーライドする。既存教材との互換性を維持。
        protected virtual void DrawQuestion(LearningRenderContext c,TState state,GuidedAssessmentDefinition assessment,Action<bool,string> submitWithMistake) =>
            DrawQuestion(c,state,assessment,ok=>submitWithMistake(ok,null));
        protected abstract string Hint(GuidedAssessmentDefinition assessment);
        protected virtual string DetailedHint(GuidedAssessmentDefinition assessment)=>"操作前の値と操作後の値を見比べ、どの条件で結果が変化するか整理しよう。";
        protected virtual void AnimationStarted(TState state,int from,int to) {}
        protected virtual int AdvanceVisual(int from,int to)=>from<to?from+1:to;

        public LearningProjection Render(LearningRenderContext c)
        {
            if(disposed) throw new ObjectDisposedException(GetType().Name);
            context=c;
            // 履歴の表示中は Question が無い。別の問題が出たときだけ、書きかけを消す。
            if(c.State.Question!=null && draftQuestionId!=c.State.Question.InstanceId)
            {
                draftQuestionId=c.State.Question.InstanceId;
                draftValue="";
                draftMap.Clear();
                draftSelection.Clear();
                draftExplicitNone=false;
            }
            Clear(c.Model);Clear(c.Operations);Clear(c.Assessment);
            var free=c.AllowsFreeOperation;
            var frame=c.Frame;
            var state=Source.Current;
            if(!free && frame.IsReviewing && !Source.TryAt(frame.After,out state))
                throw new InvalidOperationException("履歴の教材状態がありません。");
            bool mask=c.ShouldMaskSolution;
            var focus=focusTargets=new Dictionary<string,RectTransform>(StringComparer.Ordinal) { ["model"]=c.Model };
            bool animating=!free && !c.ReadOnly && (frame.PendingConditions & LearningCondition.AnimationCompleted)!=0 &&
                (frame.PendingConditions & LearningCondition.AcceptedOperation)==0;
            if(animating)
            {
                if(!animationToken.HasValue || !animationToken.Value.Equals(frame.Token))
                {
                    bool sameAnimation=animationToken.HasValue && animationStart.Equals(frame.Before) && animationEnd.Equals(frame.After);
                    animationToken=frame.Token;
                    if(!sameAnimation)
                    {
                    animationStart=frame.Before;animationEnd=frame.After;elapsed=0f;animationAfter=state;
                    // 保存復元直後は開始位置==終了位置。確定した結果を描画してから通知する。
                    if(!Source.TryAt(frame.Before,out animationBefore))animationBefore=state;
                    visualPosition=frame.Before.Position; targetPosition=frame.After.Position;
                    AnimationStarted(state,visualPosition,targetPosition);
                    }
                }
                DrawModel(c,visualPosition==targetPosition?animationAfter:animationBefore,visualPosition,mask,focus);
            }
            else
            {
                animationToken=null;
                DrawModel(c,state,free?Source.Position.Position:frame.After.Position,mask,focus);
            }
            if(free) DrawFreeControls(c);
            else if(c.AllowsGuidedOperation && phase?.Operation!=null)
            {
                var operationError=Label(c.Operations,"OperationError","");
                UiKit.Button(UiKit.Row(c.Operations,"GuidedOperation",44),"ApplyOperation",OperationLabel(phase,state),()=>
                {
                    if(!Live(c))return;
                    if(!Source.TryOperate(frame,phase,out var reason))
                        UiKit.SetWrapped(operationError,reason??"この操作は受理できません。");
                    else c.Emit(LearningFlowSignal.OperationAccepted(frame.Token,Source.Position));
                },20);
            }

            if(c.AllowsAnswer && (frame.PendingConditions & LearningCondition.AcceptedOperation)==0)
            {
                if(c.State.Question==null)
                    c.Emit(LearningFlowSignal.QuestionReady(frame.Token,Source.NewQuestion(frame)));
                else
                {
                    var assessment=Source.Definition.Assessments[frame.AssessmentRef];
                    DrawQuestion(c,state,assessment,(correct,mistakeId)=>EmitAnswer(c,correct,mistakeId));
                    if(!frame.HideAnswerAids)
                    {
                        if(hintNumber>0)Label(c.Assessment,"HintText",hint??(hintNumber==1?Hint(assessment):DetailedHint(assessment)));
                        if(hintNumber<2)
                            UiKit.Button(UiKit.Row(c.Assessment,"HintRow",40),"Hint","ヒント",()=>
                            {
                                if(!Live(c))return;
                                hintNumber++;hint=hintNumber==1?Hint(assessment):DetailedHint(assessment);
                                c.Emit(LearningFlowSignal.HintShown(frame.Token,hintNumber));
                            },18);
                    }
                }
            }
            if(!free && !c.ReadOnly && frame.Phase==LearningPhase.Check && c.State.Status==LearningRunStatus.Completed &&
                c.State.Assessment?.EventuallyCorrect==true)
                Label(c.Assessment,"CheckFeedback",c.State.Assessment.FirstTryCorrect==true?"正解です。":"再挑戦で正解しました。");
            if(!free && !c.ReadOnly && frame.Phase==LearningPhase.Reveal)
            {
                foreach(var result in frame.VerifiedPredictions)
                    Label(c.Assessment,"PredictionFeedback",result.Value?"予測と計算結果は一致しました。":"予測と計算結果が異なりました。表示された実験結果を確認しましょう。");
                var step=Source.Definition.StepsById[frame.StepId];
                foreach(var p in step.Phases)
                {
                    if(p.Phase!=LearningPhase.Predict || p.AssessmentRef==null)continue;
                    var a=Source.Definition.Assessments[p.AssessmentRef];
                    c.PredictionVerified(new LearningAssessmentKey(Source.Definition.Id,frame.RunId,frame.StepId,a.QuestionGroupId,p.Phase));
                }
            }
            return new LearningProjection(focus,frame.HideAnswerAids && !free);
        }
        protected void FreeChange(LearningRenderContext c,Action change)
        {
            if(!Live(c)||!c.AllowsFreeOperation)return;
            change();Render(c);
        }

        public void TickAnimation(float deltaTime)
        {
            if(disposed||paused||!animationToken.HasValue||context==null)return;
            elapsed+=deltaTime;
            if(elapsed<0.35f)return;
            elapsed=0f;
            if(visualPosition!=targetPosition)visualPosition=AdvanceVisual(visualPosition,targetPosition);
            // 即時操作（位置が同じ）の場合も、受理後のモデルを描画したことが完了条件。
            Clear(context.Model);
            bool mask=context.ShouldMaskSolution;
            focusTargets=new Dictionary<string,RectTransform>(StringComparer.Ordinal) { ["model"]=context.Model };
            DrawModel(context,animationAfter,visualPosition,mask,focusTargets);
            if(visualPosition==targetPosition)
            {
                var token=animationToken.Value;animationToken=null;
                context.Emit(LearningFlowSignal.AnimationCompleted(token));
            }
        }
        public void SetAnimationPaused(bool value)=>paused=value;
        public void Dispose(){disposed=true;context=null;animationToken=null;}

        protected void EmitAnswer(LearningRenderContext c,bool correct,string mistakeId=null)
        {
            if(!Live(c) || c.State.Question==null)return;
            var id=c.State.Question.InstanceId;
            var code=correct?null:mistakeId;
            c.Emit(c.Frame.Phase==LearningPhase.Predict
                ?LearningFlowSignal.Prediction(c.Frame.Token,id,correct,code)
                :LearningFlowSignal.Answer(c.Frame.Token,id,correct,code));
        }

        protected string GetDraft(string key,string fallback="") => draftMap.TryGetValue(key,out var v)?v:fallback;
        protected void SetDraft(string key,string value) { if(draftQuestionId!=null)draftMap[key]=value??""; }

        protected void RefreshView(LearningRenderContext c)
        {
            if(!Live(c))return;
            Render(c);
        }

        /// <summary>複数選択トグルUI（「該当なし」対応・形式切替時の選択保持・誤答分類送信に対応）。</summary>
        protected void MultiSelectChoices(LearningRenderContext c,string name,string prompt,
            IReadOnlyList<(string key,string label)> options,
            Func<IReadOnlyCollection<string>,GuidedAnswerResult> grade,
            Action<bool,string> submitWithMistake,bool allowNone=true,int perRow=2,string noneLabel="該当なし",
            string buttonLabel="回答を確定")
        {
            var p=Label(c.Assessment,"QuestionPrompt",prompt,UiKit.Pick(19,16));
            UiKit.SetWrapped(p,prompt);
            var items=new List<(string id,string label,bool selected,Action onClick)>(options.Count+(allowNone?1:0));
            for(int i=0;i<options.Count;i++)
            {
                var opt=options[i];
                bool sel=draftSelection.Contains(opt.key);
                items.Add((opt.key,(sel?"[選択] ":"")+opt.label,sel,()=>
                {
                    if(!Live(c))return;
                    draftExplicitNone=false;
                    if(!draftSelection.Add(opt.key))draftSelection.Remove(opt.key);
                    RefreshView(c);
                }));
            }
            if(allowNone)
            {
                bool noneSel=draftExplicitNone && draftSelection.Count==0;
                items.Add(("none",(noneSel?"[選択] ":"")+noneLabel,noneSel,()=>
                {
                    if(!Live(c))return;
                    draftSelection.Clear();
                    draftExplicitNone=!noneSel;
                    RefreshView(c);
                }));
            }
            GuidedAnswerWidgets.ChoiceGrid(c.Assessment,name,items,perRow);
            var error=Label(c.Assessment,"InputError","",UiKit.Pick(17,14));
            var subBtn=UiKit.Button(UiKit.Row(c.Assessment,"SubmitRow",UiKit.Pick(46,38)),"SubmitAnswer",buttonLabel,()=>
            {
                if(!Live(c))return;
                if(draftSelection.Count==0 && !draftExplicitNone)
                {
                    UiKit.SetWrapped(error,"1つ以上選ぶか「"+noneLabel+"」を押してから確定してください。まだ採点していません。");
                    return;
                }
                var res=grade(draftSelection);
                submitWithMistake(res.Correct,res.MistakeId);
            },UiKit.Pick(19,16));
            var subTxt=subBtn.GetComponentInChildren<Text>();
            if(subTxt!=null)subTxt.verticalOverflow=VerticalWrapMode.Overflow;
        }

        protected void InputWithMistake(Transform parent,string caption,Func<string,GuidedAnswerResult?> grade,
            Action<bool,string> submitWithMistake,string buttonLabel="回答を確定")
        {
            Label(parent,"QuestionPrompt",caption);
            var panel=UiKit.CreatePanel("AnswerInput",parent,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,UiKit.ButtonColor);
            UiKit.Height(panel,UiKit.Pick(44,38));
            var field=panel.gameObject.AddComponent<InputField>();
            var text=UiKit.CreateText("InputText",panel.transform,"",UiKit.Pick(19,16),UiKit.TextColor,TextAnchor.MiddleLeft,
                Vector2.zero,Vector2.one,new Vector2(10,4),new Vector2(-10,-4));
            text.supportRichText=false;
            field.textComponent=text;field.targetGraphic=panel;field.lineType=InputField.LineType.SingleLine;
            var questionId=draftQuestionId;
            if(questionId!=null)
            {
                field.text=draftValue??"";
                field.onValueChanged.AddListener(value=>{if(draftQuestionId==questionId)draftValue=value;});
            }
            var error=Label(parent,"InputError","");
            var subBtn=UiKit.Button(UiKit.Row(parent,"SubmitRow",UiKit.Pick(46,38)),"SubmitAnswer",buttonLabel,()=>
            {
                var result=string.IsNullOrWhiteSpace(field.text)?(GuidedAnswerResult?)null:grade(field.text.Trim());
                if(!result.HasValue){UiKit.SetWrapped(error,"入力形式を確認してください。まだ採点していません。");return;}
                submitWithMistake(result.Value.Correct,result.Value.MistakeId);
            },UiKit.Pick(19,16));
            var subTxt=subBtn.GetComponentInChildren<Text>();
            if(subTxt!=null)subTxt.verticalOverflow=VerticalWrapMode.Overflow;
        }

        protected static void Choices(Transform parent,string name,IEnumerable<(string label,Action act)> choices)
        {
            var row=UiKit.Row(parent,name,44);
            int i=0;
            foreach(var choice in choices)UiKit.Button(row,name+(i++),choice.label,choice.act,19);
        }
        // 入力が空・不正なら採点しない。解析結果は各教材のPure採点器へ渡す。
        protected void Input(Transform parent,string caption,Func<string,bool?> grade,Action<bool> submit,string buttonLabel="回答を確定")
        {
            Label(parent,"QuestionPrompt",caption);
            var panel=UiKit.CreatePanel("AnswerInput",parent,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,UiKit.ButtonColor);
            UiKit.Height(panel,46);
            var field=panel.gameObject.AddComponent<InputField>();
            var text=UiKit.CreateText("InputText",panel.transform,"",20,UiKit.TextColor,TextAnchor.MiddleLeft,
                Vector2.zero,Vector2.one,new Vector2(10,4),new Vector2(-10,-4));
            text.supportRichText=false;
            field.textComponent=text;field.targetGraphic=panel;field.lineType=InputField.LineType.SingleLine;
            var questionId=draftQuestionId;
            if(questionId!=null)
            {
                field.text=draftValue??"";
                field.onValueChanged.AddListener(value=>{if(draftQuestionId==questionId)draftValue=value;});
            }
            var error=Label(parent,"InputError","");
            UiKit.Button(UiKit.Row(parent,"SubmitRow",44),"SubmitAnswer",buttonLabel,()=>
            {
                var result=string.IsNullOrWhiteSpace(field.text)?(bool?)null:grade(field.text.Trim());
                if(!result.HasValue){UiKit.SetWrapped(error,"入力形式を確認してください。まだ採点していません。");return;}
                submit(result.Value);
            },20);
        }
    }
}
