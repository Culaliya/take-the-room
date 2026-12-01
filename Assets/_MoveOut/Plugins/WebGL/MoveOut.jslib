mergeInto(LibraryManager.library, {
  MO_Download: function (name, b64) {
    var n = UTF8ToString(name);
    var d = UTF8ToString(b64);
    var a = document.createElement('a');
    a.href = 'data:image/png;base64,' + d;
    a.download = n;
    document.body.appendChild(a);
    a.click();
    a.remove();
  }
});
