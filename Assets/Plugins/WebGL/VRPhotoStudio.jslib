mergeInto(LibraryManager.library, {
  // Hands a PNG to the browser as a normal file download.
  VRPS_DownloadPng: function (dataPtr, length, namePtr) {
    var name = UTF8ToString(namePtr);
    var bytes = HEAPU8.slice(dataPtr, dataPtr + length); // copy: Unity reuses this memory
    var url = URL.createObjectURL(new Blob([bytes], { type: "image/png" }));
    var a = document.createElement("a");
    a.href = url;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    setTimeout(function () { URL.revokeObjectURL(url); }, 10000);
  },

  // macOS browsers never send "key up" for a key pressed together with Cmd, so after Cmd+Z
  // Unity would think Z is still held and the camera would keep rolling. Send it ourselves.
  VRPS_FixStuckKeys: function () {
    if (window.vrpsKeysFixed) return;
    window.vrpsKeysFixed = true;
    var held = {};
    window.addEventListener("keydown", function (e) {
      if (e.metaKey && e.key !== "Meta") held[e.code] = e.key;
    }, true);
    window.addEventListener("keyup", function (e) {
      delete held[e.code];
      if (e.key !== "Meta") return;
      var codes = held;
      held = {};
      Object.keys(codes).forEach(function (code) {
        (document.activeElement || document.body).dispatchEvent(
          new KeyboardEvent("keyup", { code: code, key: codes[code], bubbles: true, cancelable: true }));
      });
    }, true);
  }
});
