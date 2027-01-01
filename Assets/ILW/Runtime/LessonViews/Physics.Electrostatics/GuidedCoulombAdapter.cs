using System;
using System.Collections.Generic;
using System.Globalization;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using UnityEngine;

namespace ILW.LessonViews.Physics.Electrostatics
{
    public sealed class GuidedCoulombAdapter : GuidedPilotAdapter<GuidedCoulombScenario,GuidedCoulombState>
    {
        private readonly GuidedCoulombSource coulomb;
        public GuidedCoulombAdapter(GuidedScenarioCatalog<GuidedCoulombScenario> catalog):this(new GuidedCoulombSource(catalog)){}
        private GuidedCoulombAdapter(GuidedCoulombSource source):base(source){coulomb=source;}
        private static string Setting(CoulombResult r)=>"q1 = "+CoulombTexts.NanoCoulomb(r.Setting.Q1)+"    q2 = "+CoulombTexts.NanoCoulomb(r.Setting.Q2)+"    r = "+CoulombTexts.Centimeter(r.Setting.R);
        protected override void DrawModel(LearningRenderContext c,GuidedCoulombState state,int position,bool mask,Dictionary<string,RectTransform> focus)
        {
            UiKit.Height(c.Model,UiKit.Pick(360f,300f));
            var s=state.Scenario;
            var r=position==0?s.Before:s.After;
            if(!mask&&c.Frame.Phase==LearningPhase.Remedy)r=s.After;
            if(mask)
            {
                // 問題入力は両端の設定を残し、計算結果・矢印・倍率・変換済み値を隠す。
                Label(c.Model,"BeforeSetting","基準： "+Setting(s.Before),18);
                Label(c.Model,"AfterSetting","対象： "+Setting(s.After),18);
                r=s.After;
            }
            else Label(c.Model,"Setting",Setting(r),20);
            var plane=UiKit.CreateRect("ChargePlane",c.Model,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            UiKit.Height(plane,110);
            float centerScale=UiKit.Pick(700f,350f);
            float x1=Mathf.Min(-22,(float)r.Charge1.Position.X*centerScale),x2=Mathf.Max(22,(float)r.Charge2.Position.X*centerScale);
            DrawCharge(plane,x1,r.Setting.Q1,"q1");DrawCharge(plane,x2,r.Setting.Q2,"q2");
            if(!mask && r.Magnitude>0)
            {
                float length=(float)CoulombDisplay.ForceScale.Length(r.Magnitude)*UiKit.Pick(120f,70f);
                DrawArrow(plane,x1,(int)System.Math.Sign(r.ForceOn1.X),length,-1);
                DrawArrow(plane,x2,(int)System.Math.Sign(r.ForceOn2.X),length,1);
            }
            if(!mask)
            {
                Label(c.Model,"Force","|F| = "+CoulombTexts.Force(r.Magnitude)+" （矢印長は対数表示）",20);
                if((state.Applied&&position==1)||c.Frame.Phase==LearningPhase.Remedy)Label(c.Model,"Ratio","基準に対する倍率："+s.Comparison.RatioText,20);
                Label(c.Model,"Formula","F = k |q1 q2| / r²  （真空中、SI単位。距離は数値を参照）",18);
            }
        }
        private static void DrawCharge(RectTransform plane,float x,int q,string name)
        {
            var color=q>0?new Color(.8f,.24f,.24f):q<0?new Color(.18f,.42f,.83f):Color.gray;
            var panel=UiKit.CreatePanel(name,plane,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(x-18,-18),new Vector2(x+18,18),color);
            UiKit.CreateText("Sign",panel.transform,q>0?"+":q<0?"−":"0",22,UiKit.TextColor,TextAnchor.MiddleCenter,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            UiKit.CreateText("Label",plane,name,19,UiKit.TextColor,TextAnchor.MiddleCenter,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(x-20,-43),new Vector2(x+20,-20));
        }
        private static void DrawArrow(RectTransform plane,float x,int direction,float length,int outside)
        {
            // 既存3Dの約束どおり電荷の外側に表示し、引力も正しい向きを指す。
            float near=x+outside*20,far=near+outside*length;
            var anchor=new Vector2(.5f,.5f);
            UiKit.CreatePanel("ForceArrow",plane,anchor,anchor,new Vector2(Mathf.Min(near,far),-2),new Vector2(Mathf.Max(near,far),2),UiKit.WarningColor);
            float tip=direction==outside?far:near;
            UiKit.CreateText("ForceTip",plane,direction>0?"▶":"◀",18,UiKit.WarningColor,TextAnchor.MiddleCenter,
                anchor,anchor,new Vector2(tip-9,-12),new Vector2(tip+9,12));
        }
        protected override string OperationLabel(LearningPhaseDefinition definition,GuidedCoulombState state)=>"設定を適用："+Setting(state.Scenario.After);
        protected override string DetailedHint(GuidedAssessmentDefinition a)=>"nC は 10^(-9) C、cm は 10^(-2) m。前後の力を比べるとき、距離の倍率の2乗が分母になる。";
        protected override string Hint(GuidedAssessmentDefinition a)=>"電荷の符号から向きを考える。大きさは電荷量の積に比例し、距離の2乗に反比例する。";
        protected override void DrawFreeControls(LearningRenderContext c)
        {
            Input(c.Operations,"自由実験：q1(nC), q2(nC), 距離(cm)を整数で入力",s=>
            {
                var a=s.Split(',');if(a.Length!=3||!int.TryParse(a[0],out var q1)||!int.TryParse(a[1],out var q2)||!int.TryParse(a[2],out var r))return null;
                try
                {
                    var setting=new CoulombSetting(q1,q2,r);if(!setting.IsValid)return null;
                    FreeChange(c,()=>coulomb.ApplyFreeSetting(setting));return true;
                }
                catch(ArgumentException){return null;}
            },_=>{},"設定を適用");
        }
        private static bool Number(string s,out double x)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&!double.IsNaN(x)&&!double.IsInfinity(x);
        protected override void DrawQuestion(LearningRenderContext c,GuidedCoulombState state,GuidedAssessmentDefinition a,Action<bool> submit)
        {
            var s=state.Scenario;
            switch(a.EvaluatorId)
            {
                case "coulomb.direction":
                    Label(c.Assessment,"QuestionPrompt","対象の2点電荷の力の向きは？");
                    Choices(c.Assessment,"Direction",new[]{("引力",(Action)(()=>submit(s.GradeDirection(Interaction.Attract)))),
                        ("斥力",(Action)(()=>submit(s.GradeDirection(Interaction.Repel)))),
                        ("力は0",(Action)(()=>submit(s.GradeDirection(Interaction.None))))});break;
                case "coulomb.ratio":
                    Input(c.Assessment,"対象の力の大きさは基準の何倍か（小数または 分子/分母）",x=>
                    {
                        if(Number(x,out var n))return s.GradeRatio(n);
                        var p=x.Split('/');if(p.Length==2&&Number(p[0],out var a1)&&Number(p[1],out var b)&&b!=0)return s.GradeRatio(a1/b);
                        return null;
                    },submit);break;
                case "coulomb.reaction":
                    Input(c.Assessment,"左電荷の力、右電荷の力、大きさが同じかを入力（左=-1,右=1,力なし=0、同じ=1,異なる=0）",x=>
                    {
                        var p=x.Split(',');if(p.Length!=3||!int.TryParse(p[0],out var l)||!int.TryParse(p[1],out var r)||!int.TryParse(p[2],out var e)||
                            l< -1||l>1||r< -1||r>1||e<0||e>1)return null;
                        return s.GradeReaction(l,r,e==1);
                    },submit);break;
                default:
                    Input(c.Assessment,"k = "+PhysicalConstants.Coulomb.ToString("G12",CultureInfo.InvariantCulture)+" N·m²/C²。q1(C),q2(C),r(m),|F|(N) を入力（カンマ区切り。指数表記可）",x=>
                    {
                        var p=x.Split(',');if(p.Length!=4||!Number(p[0],out var q1)||!Number(p[1],out var q2)||!Number(p[2],out var r)||!Number(p[3],out var f))return null;
                        return s.GradeSi(q1,q2,r,f);
                    },submit);break;
            }
        }
    }
}
