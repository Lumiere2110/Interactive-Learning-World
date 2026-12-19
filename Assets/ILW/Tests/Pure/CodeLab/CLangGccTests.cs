using NUnit.Framework;

namespace ILW.Tests.Pure.CodeLab
{
    /// <summary>コード実験室の仮想機械が、gcc と同じ出力・終了コードになることを確かめる（設計書 docs/CODE_LAB_DESIGN.md 8 章の 1）。</summary>
    public class CLangGccTests
    {
        [Test]
        public void SmallProgramsMatchGcc() => CLangCheck.AllSame(CLangPrograms.All());
    }
}
