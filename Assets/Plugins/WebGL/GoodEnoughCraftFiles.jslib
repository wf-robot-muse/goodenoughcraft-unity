mergeInto(LibraryManager.library, {
  GEC_SyncFs: function () {
    if (typeof FS === 'undefined' || !FS.syncfs) return;
    // Coalesce overlapping syncs: one in flight, at most one queued.
    if (window.__gecSyncing) { window.__gecSyncQueued = true; return; }
    window.__gecSyncing = true;
    var done = function (err) {
      if (err) console.warn('GoodEnoughCraft FS sync failed', err);
      window.__gecSyncing = false;
      if (window.__gecSyncQueued) {
        window.__gecSyncQueued = false;
        window.__gecSyncing = true;
        FS.syncfs(false, done);
      }
    };
    FS.syncfs(false, done);
  },
  GEC_DownloadFile: function (namePtr, base64Ptr) {
    var name = UTF8ToString(namePtr);
    var base64 = UTF8ToString(base64Ptr);
    var binary = atob(base64);
    var bytes = new Uint8Array(binary.length);
    for (var i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
    var blob = new Blob([bytes], { type: 'application/zip' });
    var url = URL.createObjectURL(blob);
    var a = document.createElement('a');
    a.href = url;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    setTimeout(function () { URL.revokeObjectURL(url); }, 5000);
  },
  GEC_PickImportFile: function () {
    var input = document.createElement('input');
    input.type = 'file';
    input.accept = '.zip,application/zip';
    input.style.display = 'none';
    // Append to the DOM: some browsers (Safari) ignore click() on a
    // detached file input.
    document.body.appendChild(input);
    var cleanup = function () {
      if (input.parentNode) input.parentNode.removeChild(input);
    };
    input.onchange = function () {
      if (!input.files || input.files.length === 0) { cleanup(); return; }
      var file = input.files[0];
      cleanup();
      // Base64 bridge ceiling; keep in step with GameApp.
      if (file.size > 36 * 1024 * 1024) {
        if (typeof SendMessage === 'function') {
          SendMessage('GameApp', 'OnWebImportError',
            'File too large for browser import (36 MB max).');
        }
        return;
      }
      var reader = new FileReader();
      reader.onload = function () {
        var bytes = new Uint8Array(reader.result);
        var binary = '';
        var chunk = 0x8000;
        for (var i = 0; i < bytes.length; i += chunk) {
          binary += String.fromCharCode.apply(
            null, bytes.subarray(i, Math.min(i + chunk, bytes.length)));
        }
        var base64 = btoa(binary);
        if (typeof SendMessage === 'function') {
          SendMessage('GameApp', 'OnWebImportBase64', base64);
        } else if (typeof unityInstance !== 'undefined' && unityInstance) {
          unityInstance.SendMessage('GameApp', 'OnWebImportBase64', base64);
        }
      };
      reader.onerror = function () {
        if (typeof SendMessage === 'function') {
          SendMessage('GameApp', 'OnWebImportError',
            'Could not read the selected file.');
        }
      };
      reader.readAsArrayBuffer(file);
    };
    input.click();
  },
  // Loop 5 audio fix (2026-12-15): browsers start the
  // AudioContext suspended; iOS Safari only resumes it inside a
  // real gesture handler (touchend/click/keydown), synchronously.
  // Unity's context lives on WEBAudio in this JS scope. Keep the
  // listeners installed: iOS can re-interrupt the context
  // (backgrounding, calls) and the next gesture revives it.
  GEC_InstallAudioUnlock: function () {
    if (window.__gecAudioUnlockInstalled) return;
    window.__gecAudioUnlockInstalled = true;
    var resume = function () {
      try {
        if (typeof WEBAudio !== 'undefined' && WEBAudio.audioContext &&
            WEBAudio.audioContext.state !== 'running') {
          WEBAudio.audioContext.resume();
        }
      } catch (e) { /* never break input on audio errors */ }
    };
    ['touchend', 'click', 'keydown', 'pointerdown'].forEach(
      function (type) {
        document.addEventListener(type, resume, true);
      });
    window.__gecResumeAudio = resume;
  },
  GEC_ResumeAudio: function () {
    if (window.__gecResumeAudio) window.__gecResumeAudio();
  }
});
