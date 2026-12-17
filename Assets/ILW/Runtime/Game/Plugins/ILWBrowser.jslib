// ILW：Web 版で、マウスが画面に閉じ込められているか（ポインターロック）を調べる。
// ブラウザは閉じ込め中の Esc をゲームに渡さず、閉じ込めを外すだけなので、外れたことを見てメニューを開く。
mergeInto(LibraryManager.library, {
  ILW_IsPointerLocked: function () {
    return document.pointerLockElement ? 1 : 0;
  }
});
