// ILW：Web 版だけの、ブラウザの機能。
// - ポインターロック：ブラウザは閉じ込め中の Esc をゲームに渡さず、閉じ込めを外すだけなので、外れたことを見てメニューを開く。
// - コピー・書き出し・読み込み：外には何も送らない（クリップボード・ダウンロード・選んだファイルを読むだけ）。
mergeInto(LibraryManager.library, {
  ILW_IsPointerLocked: function () {
    return document.pointerLockElement ? 1 : 0;
  },

  ILW_CopyText: function (textPtr, targetPtr) {
    var text = UTF8ToString(textPtr), target = UTF8ToString(targetPtr);
    var done = function (ok) { SendMessage(target, 'OnCopied', ok ? 1 : 0); };
    // 自動で写せないブラウザでは、選んで写せる枠を出す
    var byHand = function () {
      var box = document.createElement('div');
      box.id = 'ilw-copy-box';
      box.style.cssText = 'position:fixed;inset:0;z-index:9999;background:rgba(0,0,0,.7);display:flex;flex-direction:column;align-items:center;justify-content:center;gap:12px;padding:16px;box-sizing:border-box';
      var area = document.createElement('textarea');
      area.value = text;
      area.readOnly = true;
      area.style.cssText = 'width:min(760px,100%);height:60%;font-size:16px;padding:12px;box-sizing:border-box';
      var close = document.createElement('button');
      close.textContent = '閉じる';
      close.style.cssText = 'font-size:18px;padding:10px 28px';
      close.onclick = function () { box.remove(); };
      // ゲームがキーを取らないようにする（Ctrl+C を使えるように）
      ['keydown', 'keyup', 'keypress'].forEach(function (n) { box.addEventListener(n, function (e) { e.stopPropagation(); }); });
      box.appendChild(area);
      box.appendChild(close);
      document.body.appendChild(box);
      area.focus();
      area.select();
      var ok = false;
      try { ok = document.execCommand('copy'); } catch (e) { ok = false; }
      if (ok) box.remove();
      done(ok);
    };
    if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(text).then(function () { done(true); }, byHand);
    else byHand();
  },

  ILW_SaveFile: function (namePtr, textPtr) {
    var url = URL.createObjectURL(new Blob([UTF8ToString(textPtr)], { type: 'application/json' }));
    var a = document.createElement('a');
    a.href = url;
    a.download = UTF8ToString(namePtr);
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(function () { URL.revokeObjectURL(url); }, 10000);
  },

  ILW_PickFile: function (targetPtr) {
    var target = UTF8ToString(targetPtr);
    var input = document.createElement('input');
    input.type = 'file';
    input.accept = '.json,application/json';
    input.onchange = function () {
      var file = input.files[0];
      if (!file) return;
      if (file.size > 20 * 1024 * 1024) { SendMessage(target, 'OnFileProblem', 'ファイルが大きすぎる（20 MB まで）。'); return; }
      file.text().then(function (t) { SendMessage(target, 'OnFileText', t); }, function () { SendMessage(target, 'OnFileProblem', 'ファイルを開けない。'); });
    };
    input.click();
  }
});
