mergeInto(LibraryManager.library, {
  // The canvas's pixels per CSS pixel. A value above 0 sets it (Unity resizes the canvas on its next frame); returns the current one.
  // Used by ?prof=0&bench to weigh what the full-density canvas costs on a phone apart from drawing the city.
  CanvasDpr: function (v) {
    if (v > 0) Module.devicePixelRatio = v;
    return Module.devicePixelRatio || window.devicePixelRatio || 1;
  },
});
