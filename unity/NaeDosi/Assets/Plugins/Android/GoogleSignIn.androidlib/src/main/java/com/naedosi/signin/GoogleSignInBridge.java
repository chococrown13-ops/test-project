package com.naedosi.signin;

import android.app.Activity;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

/**
 * The phone's own Google account sheet (Credential Manager). The Google ID token it returns goes back to the game
 * ("ok|token", or "err|message"), which trades it for a Firebase session (Ui/Cloud.cs).
 */
public final class GoogleSignInBridge {
    private GoogleSignInBridge() {}

    public static void signIn(final Activity activity, final String webClientId, final String gameObject, final String method) {
        activity.runOnUiThread(() -> {
            GetSignInWithGoogleOption option = new GetSignInWithGoogleOption.Builder(webClientId).build();
            GetCredentialRequest request = new GetCredentialRequest.Builder().addCredentialOption(option).build();
            CredentialManager.create(activity).getCredentialAsync(activity, request, null, activity.getMainExecutor(),
                new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                    @Override public void onResult(GetCredentialResponse response) {
                        Credential c = response.getCredential();
                        if (c instanceof CustomCredential && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(c.getType())) {
                            send(gameObject, method, "ok|" + GoogleIdTokenCredential.createFrom(c.getData()).getIdToken());
                        } else send(gameObject, method, "err|알 수 없는 로그인 응답");
                    }
                    @Override public void onError(GetCredentialException e) {
                        if (e instanceof GetCredentialCancellationException) return;
                        send(gameObject, method, "err|" + e.getMessage());
                    }
                });
        });
    }

    /** UnityPlayer.UnitySendMessage, looked up at run time (this library is built without Unity's classes). */
    private static void send(String go, String method, String msg) {
        try {
            Class.forName("com.unity3d.player.UnityPlayer").getMethod("UnitySendMessage", String.class, String.class, String.class).invoke(null, go, method, msg);
        } catch (Exception ignored) { }
    }
}
