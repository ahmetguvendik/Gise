// Kayıt formundaki "Ben robot değilim" kutusu: Keycloak onu küçük (kare) boyda ve her zaman açık renkli basar. Google kutuyu
// çizmeden önce sayfanın rengine (sistemin açık/koyu ayarı, tema gibi) ve geniş boya çevrilir; dar ekranda küçük kalır.
(function () {
  var NORMAL_WIDTH_PX = 360;

  var observer = new MutationObserver(function () {
    var box = document.querySelector('.g-recaptcha');
    if (!box) return;
    box.setAttribute('data-theme', window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light');
    box.setAttribute('data-size', window.innerWidth < NORMAL_WIDTH_PX ? 'compact' : 'normal');
    observer.disconnect();
  });
  observer.observe(document.documentElement, { childList: true, subtree: true });
  document.addEventListener('DOMContentLoaded', function () { observer.disconnect(); });
})();
