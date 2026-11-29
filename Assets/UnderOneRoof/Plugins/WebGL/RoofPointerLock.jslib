// Under One Roof: reads the browser's real pointer-lock state (Unity's Cursor.lockState reports the
// requested state, not whether the browser granted it) and asks for the lock inside a real click,
// the only place browsers allow it.
mergeInto(LibraryManager.library, {
  RoofPointerLocked: function () {
    return document.pointerLockElement ? 1 : 0;
  },
  RoofWantPointerLock: function (want) {
    var canvas = Module.canvas || document.querySelector("#unity-canvas");
    window.roofWantLock = !!want;
    if (canvas && !window.roofLockHooked) {
      window.roofLockHooked = true;
      canvas.addEventListener("mousedown", function () {
        if (window.roofWantLock && document.pointerLockElement !== canvas) {
          var request = canvas.requestPointerLock();
          if (request && request.catch) request.catch(function () {}); // refused: the game keeps showing "Click to steer"
        }
      });
    }
    if (!want && document.pointerLockElement) document.exitPointerLock();
  }
});
