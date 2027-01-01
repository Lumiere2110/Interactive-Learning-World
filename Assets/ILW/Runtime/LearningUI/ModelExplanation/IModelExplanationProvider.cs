using System.Collections.Generic;
using ILW.Learning.Core.ModelExplanation;
using UnityEngine;

namespace ILW.LearningUI.ModelExplanation
{
    /// <summary>
    /// 教材ごとの「モデル解説モード」を提供する契約。
    /// 再生・進行管理は Pure の <see cref="ModelExplanationPlayback"/> に委ね、
    /// 各教材は中央ステージへのモデル描画と解説終了後のシミュレーター遷移だけを担当する。
    /// </summary>
    public interface IModelExplanationProvider
    {
        string ExplanationTitle { get; }
        IReadOnlyList<ModelExplanationScene> CreateExplanationScenes();
        void RenderExplanationModel(RectTransform stage, ModelExplanationScene scene, float progress, bool compact);
        void OpenSimulatorFromExplanation(ModelExplanationScene scene);
    }
}
