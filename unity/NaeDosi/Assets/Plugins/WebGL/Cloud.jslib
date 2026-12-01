mergeInto(LibraryManager.library, {
  // Google sign-in through Firebase (loaded by the page, see the WebGL template). The session's ID token goes to the game
  // object's OnWebAuth whenever it changes (sign-in, hourly refresh, sign-out).
  CloudWatch: function (go) {
    var g = UTF8ToString(go);
    window.__cloudGo = g;
    if (!window.firebase || !firebase.auth) return;
    firebase.auth().onIdTokenChanged(function (u) {
      if (!u) { SendMessage(g, 'OnWebAuth', ''); return; }
      u.getIdToken().then(function (t) { SendMessage(g, 'OnWebAuth', [u.uid, u.email || '', u.displayName || '', t].join('\t')); });
    });
  },
  // Browsers open a sign-in popup only straight from a tap, and the game's own buttons aren't one: so a small page dialog
  // with a real button asks first.
  CloudSignIn: function () {
    var g = window.__cloudGo;
    if (!window.firebase || !firebase.auth) { SendMessage(g, 'OnWebAuth', '!로그인 기능을 불러오지 못했어요. 인터넷 연결을 확인해 주세요.'); return; }
    var old = document.getElementById('cloud-dialog'); if (old) old.remove();
    var d = document.createElement('div');
    d.id = 'cloud-dialog';
    d.innerHTML = '<div class="cd-card"><b>구글 계정으로 로그인</b><p>로그인하면 저장한 도시를 컴퓨터와 휴대폰 어디서나 이어서 할 수 있어요.</p><button class="cd-go">Google로 로그인</button><button class="cd-no">취소</button></div>';
    document.body.appendChild(d);
    d.querySelector('.cd-no').onclick = function () { d.remove(); };
    d.querySelector('.cd-go').onclick = function () {
      d.remove();
      var p = new firebase.auth.GoogleAuthProvider();
      p.setCustomParameters({ prompt: 'select_account' });
      firebase.auth().signInWithPopup(p).catch(function (e) {
        var c = (e && e.code) || '';
        if (c === 'auth/popup-closed-by-user' || c === 'auth/cancelled-popup-request') return;
        var m = c === 'auth/unauthorized-domain' ? '이 주소는 아직 로그인이 허용되지 않았어요(Firebase 승인된 도메인).' : c === 'auth/popup-blocked' ? '팝업이 막혔어요. 브라우저에서 팝업을 허용해 주세요.' : '로그인하지 못했어요. ' + (e && e.message ? e.message : c);
        SendMessage(g, 'OnWebAuth', '!' + m);
      });
    };
  },
  CloudSignOut: function () { if (window.firebase && firebase.auth) firebase.auth().signOut(); },
});
