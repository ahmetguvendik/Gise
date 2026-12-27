// Uygulama, yöneticinin kritik işleminden önce kodu küçük bir pencerede sorar (src/Client/src/auth/twoFactor.ts). O pencere
// giriş ekranı değildir: yalnızca kod, "Doğrula" ve "Vazgeç" vardır; hiçbir şey girişe ya da başa dönmez. "Vazgeç" ve süre
// dolması pencereyi kapatır (süre: otp-timer.js). Girişteki kod ekranı değişmez.
//
// Pencere dönüş adresinden tanınır: uygulama onu silent-renew.html'e dönen bir istekle açar (oidcConfig.ts,
// popup_redirect_uri), normal giriş ise uygulamanın kendisine döner. Böylece yenilenmemiş bir sekmeden açılan pencere de
// doğru görünür.
(function () {
  // İlk ekranda adreste "redirect_uri", sonrakilerde Keycloak'ın "client_data"sı bulunur (base64 JSON, "ru": dönüş adresi).
  function redirectUri() {
    var query = new URLSearchParams(window.location.search);
    if (query.get('redirect_uri')) return query.get('redirect_uri');
    try {
      var data = (query.get('client_data') || '').replace(/-/g, '+').replace(/_/g, '/');
      return JSON.parse(atob(data)).ru || '';
    } catch (e) {
      return '';
    }
  }

  if (!/\/silent-renew\.html$/.test(redirectUri())) return;
  document.documentElement.setAttribute('data-two-factor-window', '');

  function init() {
    var back = document.querySelector('[data-otp-back]');
    if (!back) return;
    // Bağlantı yerine düğme: hiçbir yere gitmez.
    var cancel = document.createElement('button');
    cancel.type = 'button';
    cancel.className = back.className;
    cancel.textContent = back.getAttribute('data-cancel-label');
    cancel.addEventListener('click', function () {
      // Uygulama bu iletiyi görünce hata göstermez: kişi kendisi vazgeçti.
      if (window.opener) window.opener.postMessage('gise-2fa-vazgecildi', window.location.origin);
      window.close();
    });
    var submit = document.querySelector('#kc-otp-login-form [type=submit]');
    if (submit) submit.textContent = back.getAttribute('data-verify-label');
    back.replaceWith(cancel);
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
