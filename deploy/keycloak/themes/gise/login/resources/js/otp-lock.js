// Kaba kuvvet koruması (realm: 5 yanlış denemede 5 dakika kilit) kilidi ancak sonraki gönderimde söyler; sayfa yenilenince
// ya da pencere yeniden açılınca da kod kutusu yine gelir. Kilit bu yüzden tarayıcıda hatırlanır ve süre dolana kadar kod
// istenmez. Bir kez kilitlenen hesapta Keycloak, başarılı girişe kadar her yeni yanlışta yeniden kilitler.
// Yalnızca görünüm: kilitliyken Keycloak doğru kodu da kabul etmez.
// Diğer kod betiklerinden önce yüklenir (theme.properties): formu onlar kurmadan kaldırır.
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
    // Gönderilen koda hata sayfası gelmediyse giriş başarılı olmuştur: Keycloak sayacı sıfırladı, tarayıcı da unutur.
    // Son yanlıştan sonra 12 saat geçince de öyle.
    if ((state.sent && !wrong && !locked) || now - state.wrong >= forget) state = {};
    delete state.sent;

    if (wrong) {
      // Aynı giriş denemesinde (sekme) art arda yanlışlar: arada başarılı giriş olamayacağından sayı Keycloak'ınkini
      // geçmez. Sınıra gelince, hesap daha önce kilitlendiyse de ilk yanlışta, Keycloak kilitlemiştir.
      var again = tab && state.tab === tab && now - state.wrong < length;
      state.count = again ? state.count + 1 : 1;
      state.tab = tab;
      state.wrong = now;
      if (state.wasLocked || state.count >= attempts) state.until = now + length;
    } else if (locked && !(state.until > now)) {
      // Kilit, kilitleyen (son yanlış) denemeden başlar; bu tarayıcıda o an bilinmiyorsa şimdiden sayılır.
      if (!(now - state.wrong < length)) state.wrong = now;
      state.until = state.wrong + length;
    }
    if (state.until > now) state.wasLocked = true;
    write(state);

    if (!(state.until > now)) {
      // Gönderim işaretlenir; hatırlanacak bir yanlış yoksa gerek yok.
      if (form && state.wrong) form.addEventListener('submit', function () { state.sent = true; write(state); });
      return;
    }

    // Kilit bitince kod süresi baştan başlar: otp-timer.js'in bu sekme için tuttuğu eski bitiş anı silinir. Kalsaydı
    // kilit açılır açılmaz "süre doldu" sayılır, kritik işlem penceresi kapanırdı.
    try { window.sessionStorage.removeItem('gise.otpDeadline:' + tab); } catch (e) { /* depo kapalı */ }
    // Form ve "kodu yazın" açıklaması kalkar.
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
