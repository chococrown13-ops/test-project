mergeInto(LibraryManager.library, {
  // The page's localStorage, where the web version of the game keeps its saved cities (about 5 MB, against 1 MB for Unity's PlayerPrefs).
  LsGet: function (key) {
    var v = null;
    try { v = localStorage.getItem(UTF8ToString(key)); } catch (e) { v = null; }
    if (v === null) return 0;
    var n = lengthBytesUTF8(v) + 1, p = _malloc(n);
    stringToUTF8(v, p, n);
    return p;
  },
  LsSet: function (key, value) {
    try { localStorage.setItem(UTF8ToString(key), UTF8ToString(value)); return 1; } catch (e) { return 0; }
  },
  // Saving without a stall: the browser's own compressor (CompressionStream, native and off the game's thread) packs the
  // city's JSON the same way the game does ('Z' + base64 of raw DEFLATE), stores it, and hands the packed text back
  // ("token|ok|packed", "token|full" when storage is full, "token|nojs" when the browser can't, so the game packs it itself).
  LsDeflateStore: function (key, json, go, method, token) {
    var k = UTF8ToString(key), j = UTF8ToString(json), g = UTF8ToString(go), m = UTF8ToString(method), t = UTF8ToString(token);
    if (typeof CompressionStream === 'undefined') { SendMessage(g, m, t + '|nojs'); return; }
    var cs;
    try { cs = new Blob([j]).stream().pipeThrough(new CompressionStream('deflate-raw')); } catch (e) { SendMessage(g, m, t + '|nojs'); return; }
    new Response(cs).arrayBuffer().then(function (buf) {
      var b = new Uint8Array(buf), s = '', CH = 0x8000;
      for (var i = 0; i < b.length; i += CH) s += String.fromCharCode.apply(null, b.subarray(i, i + CH));
      var packed = 'Z' + btoa(s);
      try { localStorage.setItem(k, packed); } catch (e) { SendMessage(g, m, t + '|full'); return; }
      SendMessage(g, m, t + '|ok|' + packed);
    }).catch(function () { SendMessage(g, m, t + '|nojs'); });
  },
  LsRemove: function (key) {
    try { localStorage.removeItem(UTF8ToString(key)); } catch (e) { }
  },
});
