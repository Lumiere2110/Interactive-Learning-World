using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Tests.Pure.Learning;

namespace ILW.Tests.Pure.Quality
{
    /// <summary>実教材をすべて読み込んで返す（教材を足しても、ここを直さなくてよい）。</summary>
    internal static class LessonSet
    {
        private static readonly Lazy<IReadOnlyList<Type>> Types = new Lazy<IReadOnlyList<Type>>(() =>
            AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name.StartsWith("ILW.", StringComparison.Ordinal))
                .SelectMany(a => a.GetTypes())
                .Where(t => typeof(ILessonModule).IsAssignableFrom(t) && !t.IsAbstract && t.Namespace != null &&
                    t.Namespace.StartsWith("ILW.Lessons.", StringComparison.Ordinal) && t.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(t => t.FullName, StringComparer.Ordinal).ToList());

        private static readonly Lazy<IReadOnlyList<ILessonModule>> Loaded = new Lazy<IReadOnlyList<ILessonModule>>(LoadAll);

        /// <summary>問題づくりは番号だけで決まり教材の状態を変えないので、読み込みは 1 回にする。</summary>
        public static IReadOnlyList<ILessonModule> All() => Loaded.Value;

        private static IReadOnlyList<ILessonModule> LoadAll()
        {
            // 参照しているだけの教材のアセンブリを確実に読み込ませる。
            _ = new object[] { typeof(LabLesson), typeof(Lessons.Eng.Circuit.CircuitLesson), typeof(Lessons.Math.Sets.BinaryRelationLesson),
                typeof(Lessons.Info.Graph.ShortestPathLesson), typeof(Lessons.Physics.Electrostatics.CoulombLesson) };
            return Types.Value.Select(Load).ToList();
        }

        public static ILessonModule Create(string id) => All().Single(l => l.Id.Value == id);

        private static ILessonModule Load(Type type)
        {
            var lesson = (ILessonModule)Activator.CreateInstance(type);
            lesson.Initialize(new LessonContext());
            lesson.Load(LessonTestData.Load(lesson.Id.Value));
            return lesson;
        }

        public static IEnumerable<(ILessonModule lesson, string kind, Func<int, IExercise> make)> Exercises() =>
            from l in All() where l is IAssessable from k in ((IAssessable)l).ExerciseKinds
            select (l, k.Id, (Func<int, IExercise>)(seed => ((IAssessable)l).CreateExercise(k.Id, seed)));
    }
}
