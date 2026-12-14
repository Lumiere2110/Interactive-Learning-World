using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI
{
    /// <summary>
    /// 教材画面の「観察する／練習問題」のタブ（共通部品）。
    /// それぞれのタブで見せる部品を登録しておき、切り替えると出し入れする。
    /// ボタンの名前：ViewTab_Observe・ViewTab_Exercise。
    /// </summary>
    public sealed class LessonTabs
    {
        private readonly List<GameObject> observe = new List<GameObject>();
        private readonly List<GameObject> exercise = new List<GameObject>();
        private Button observeTab;
        private Button exerciseTab;

        public bool ExerciseSelected { get; private set; }

        /// <summary>右の列の一番上にタブを作る。練習問題が無い教材では練習問題のタブを押せない。</summary>
        public static LessonTabs Build(Transform right, bool hasExercises, Action<bool> onSelect)
        {
            var t = new LessonTabs();
            var row = UiKit.Row(right, "ViewTabs", 44);
            t.observeTab = UiKit.Button(row, "ViewTab_Observe", "観察する", () => onSelect(false), 22);
            t.exerciseTab = UiKit.Button(row, "ViewTab_Exercise", hasExercises ? "練習問題" : "練習問題（この教材には無い）", () => onSelect(true), 22);
            t.exerciseTab.interactable = hasExercises;
            return t;
        }

        /// <summary>build の間に parent に増えた部品を「観察する」タブのものとして登録する。</summary>
        public void Observe(Transform parent, Action build) => Collect(parent, observe, build);

        /// <summary>build の間に parent に増えた部品を「練習問題」タブのものとして登録する。</summary>
        public void Exercise(Transform parent, Action build) => Collect(parent, exercise, build);

        private static void Collect(Transform parent, List<GameObject> list, Action build)
        {
            var before = parent.childCount;
            build();
            for (var i = before; i < parent.childCount; i++) list.Add(parent.GetChild(i).gameObject);
        }

        /// <summary>タブを選んだ状態にして部品を出し入れする。</summary>
        public void Select(bool exerciseTabSelected)
        {
            ExerciseSelected = exerciseTabSelected;
            foreach (var g in observe) g.SetActive(!exerciseTabSelected);
            foreach (var g in exercise) g.SetActive(exerciseTabSelected);
            UiKit.SetSelected(observeTab, !exerciseTabSelected);
            UiKit.SetSelected(exerciseTab, exerciseTabSelected);
        }
    }
}
