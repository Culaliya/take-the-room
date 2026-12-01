mergeInto(LibraryManager.library, {
  $MO_Mouse: { ready: false, active: false, x: 0, y: 0, until: 0 },
  MO_SetMouseCapture__deps: ['$MO_Mouse'],
  MO_SetMouseCapture: function (active) {
    var canvas = Module.canvas;
    if (!MO_Mouse.ready) {
      MO_Mouse.ready = true;
      document.addEventListener('pointerlockchange', function () {
        MO_Mouse.x = MO_Mouse.y = 0;
        MO_Mouse.until = performance.now() + 200;
      });
      document.addEventListener('mousemove', function (e) {
        if (!MO_Mouse.active || performance.now() < MO_Mouse.until) return;
        if (document.pointerLockElement !== canvas && (e.target !== canvas || !(e.buttons & 2))) return;
        // Discard the browser's synthetic recenter event when capture changes.
        if (Math.abs(e.movementX) > 240 || Math.abs(e.movementY) > 240) return;
        MO_Mouse.x += e.movementX || 0;
        MO_Mouse.y -= e.movementY || 0;
      });
      canvas.addEventListener('contextmenu', function (e) { if (MO_Mouse.active) e.preventDefault(); });
    }
    MO_Mouse.active = !!active;
    MO_Mouse.x = MO_Mouse.y = 0;
    MO_Mouse.until = performance.now() + 250;
    if (!active) {
      if (document.pointerLockElement === canvas && document.exitPointerLock) document.exitPointerLock();
      return;
    }
    // Some embedded browsers decline pointer lock. Right-drag remains available.
    if (canvas.requestPointerLock && document.pointerLockElement !== canvas) {
      try {
        var request = canvas.requestPointerLock();
        if (request && request.catch) request.catch(function () {});
      } catch (ignored) {}
    }
  },
  MO_MouseLocked: function () { return document.pointerLockElement === Module.canvas ? 1 : 0; },
  MO_ReadMouse__deps: ['$MO_Mouse'],
  MO_ReadMouse: function (vertical) {
    var key = vertical ? 'y' : 'x';
    var v = MO_Mouse[key];
    MO_Mouse[key] = 0;
    return v;
  },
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
