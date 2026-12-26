mergeInto(LibraryManager.library, {
  RoomScreenCopy: function (text) {
    const copied = UTF8ToString(text);
    const ask = () => window.prompt("Copy this text", copied);
    if (navigator.clipboard) {
      navigator.clipboard.writeText(copied).catch(ask);
    } else {
      ask();
    }
  }
});
