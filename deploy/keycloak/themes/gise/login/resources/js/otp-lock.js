// Yalnızca görünüm, kilidi Keycloak uygular: yenilenen sayfada kod kutusu yine gelmesin diye.
(function () {
  var PREFIX = 'gise.otpLock:';

  // Depoda e-posta yerine özeti durur.
  function keyFor(account) {
    var hash = 5381;
    for (var i = 0; i < account.length; i++) hash = ((hash << 5) + hash + account.charCodeAt(i)) >>> 0;
    return PREFIX + hash.toString(36);
  }

  function init() {
    var box = document.querySelector('[data-otp-lock]');
    if (!box) return;
    function number(name, fallback) { return parseInt(box.getAttribute(name), 10) || fallback; }
    var attempts = number('data-attempts', 5);
    var length = number('data-seconds', 300) * 1000;
    var forget = number('data-forget', 43200) * 1000;
    var key = keyFor(box.getAttribute('data-account') || '');
    var tab = new URLSearchParams(window.location.search).get('tab_id') || '';
    var wrong = box.hasAttribute('data-wrong'); // sunucu "kod hatalı" dedi
    var locked = box.hasAttribute('data-locked'); // sunucu "kilitli" dedi
    var now = Date.now();
    var form = document.getElementById('kc-otp-login-form');

    function write(state) {
      try {
        if (state.wrong) window.localStorage.setItem(key, JSON.stringify(state));
        else window.localStorage.removeItem(key);
      } catch (e) { /* depo kapalı: yalnızca bu sayfa */ }
    }

    var state = {};
    try { state = JSON.parse(window.localStorage.getItem(key)) || {}; } catch (e) { /* depo kapalı */ }
    // Hata dönmediyse giriş başarılıdır: Keycloak gibi sayaç sıfırlanır (12 saat sonra da).
    if ((state.sent && !wrong && !locked) || now - state.wrong >= forget) state = {};
    delete state.sent;

    if (wrong) {
      // Aynı sekmedeki art arda yanlışlar Keycloak'ın sayısını geçmez; daha önce kilitlendiyse ilk yanlış yeter.
      var again = tab && state.tab === tab && now - state.wrong < length;
      state.count = again ? state.count + 1 : 1;
      state.tab = tab;
      state.wrong = now;
      if (state.wasLocked || state.count >= attempts) state.until = now + length;
    } else if (locked && !(state.until > now)) {
      // Kilit son yanlış denemeden sayılır; o an bilinmiyorsa şimdiden.
      if (!(now - state.wrong < length)) state.wrong = now;
      state.until = state.wrong + length;
    }
    if (state.until > now) state.wasLocked = true;
    write(state);

    if (!(state.until > now)) {
      if (form && state.wrong) form.addEventListener('submit', function () { state.sent = true; write(state); });
      return;
    }

    // otp-timer'ın eski bitiş anı silinir: yoksa kilit açılınca "süre doldu" sayılıp pencere kapanırdı.
    try { window.sessionStorage.removeItem('gise.otpDeadline:' + tab); } catch (e) { /* depo kapalı */ }
    document.querySelectorAll('#kc-otp-login-form, .gise-otp-hint').forEach(function (el) { el.remove(); });
    if (locked) box.querySelector('[data-lock-alert]').remove(); // sunucunun sayfası uyarıyı üstte zaten gösteriyor
    box.hidden = false;

    var out = box.querySelector('[data-lock-remaining]');
    var timer;
    function tick() {
      var left = Math.max(0, Math.ceil((state.until - Date.now()) / 1000));
      out.textContent = Math.floor(left / 60) + ':' + String(left % 60).padStart(2, '0');
      if (left === 0) {
        clearInterval(timer);
        window.location.replace(window.location.href); // kilit bitti: kod kutusu geri gelir
      }
    }
    timer = setInterval(tick, 1000);
    tick();
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
