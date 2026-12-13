mergeInto(LibraryManager.library, {
  GEC_SyncFs: function () {
    if (typeof FS !== 'undefined' && FS.syncfs) {
      FS.syncfs(false, function (err) {
        if (err) console.warn('GoodEnoughCraft FS sync failed', err);
      });
    }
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
    input.onchange = function () {
      if (!input.files || input.files.length === 0) return;
      var file = input.files[0];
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
      reader.readAsArrayBuffer(file);
    };
    input.click();
  }
});
