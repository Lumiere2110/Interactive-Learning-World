using System;
using ILW.Explainer;
using UnityEngine;

namespace ILW.LearningUI.Explainers
{
    /// <summary>モデル解説を持つ教材画面が実装する（任意）。解説データ（Resources/Explainers/教材ID.json）もあるときだけ、入口のボタンが出る。</summary>
    public interface IExplainerLessonView
    {
        /// <summary>計算エンジンとのつなぎ口。教材の今の状態は渡さない（解説は自由実験と別の計算をする）。</summary>
        IExplainerModelSource CreateExplainerSource();

        /// <summary>計算結果を描く舞台。root の下にだけ物を作る。</summary>
        IExplainerStage CreateExplainerStage(Transform root);
    }

    /// <summary>
    /// 計算結果と演出を 3D に描く（教材ごと）。毎フレーム呼ばれるので、変わっていなければ何もしないこと。
    /// 前に何を描いたかに頼らず、渡された時点の様子だけで描く（前後移動・繰り返しで順番どおりに来ないため）。
    /// </summary>
    public interface IExplainerStage : IDisposable
    {
        void Render(ExplainerSnapshot snapshot);
    }

    /// <summary>
    /// 字幕と操作の画面。差し替えるときは、これを実装して <see cref="ExplainerHost.ViewFactory"/> に入れる。
    /// 見るのは <see cref="ExplainerSnapshot"/> だけ、動かすのは <see cref="IExplainerControls"/> だけ。再生の状態を自分で持たない。
    /// </summary>
    public interface IExplainerView : IDisposable
    {
        /// <summary>部品を作る（1 回だけ）。</summary>
        void Build(ExplainerViewContext context);

        /// <summary>今の様子を描く（開いた直後と、再生中の毎フレームと、操作のたび）。</summary>
        void Render(ExplainerSnapshot snapshot);

        /// <summary>3D の図を映す範囲。ここに合わせてカメラの描く範囲が決まる。外側は不透明な部品で覆うこと。null なら画面全体。</summary>
        RectTransform StageArea { get; }
    }

    /// <summary>画面が使える場所と道具。</summary>
    public sealed class ExplainerViewContext
    {
        internal ExplainerViewContext(RectTransform root, IExplainerControls controls, ExplainerSnapshot initial, Action close)
        {
            Root = root;
            Controls = controls;
            Initial = initial;
            Close = close;
        }

        /// <summary>画面全体の Canvas。スマホでは <see cref="UiKit.SmallReference"/>、PC では 1920×1080 を基準に拡大縮小する。</summary>
        public RectTransform Root { get; }
        public IExplainerControls Controls { get; }
        /// <summary>始まる前の様子（題名・場面の名前・全体の長さ）。</summary>
        public ExplainerSnapshot Initial { get; }
        /// <summary>解説を閉じて、元の教材画面に戻る。</summary>
        public Action Close { get; }
    }
}
