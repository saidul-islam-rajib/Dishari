package platform.app.account

import android.content.Context
import android.hardware.biometrics.BiometricManager
import android.hardware.biometrics.BiometricManager.Authenticators.BIOMETRIC_STRONG
import android.hardware.biometrics.BiometricManager.Authenticators.DEVICE_CREDENTIAL
import android.hardware.biometrics.BiometricPrompt
import android.os.Build
import android.os.CancellationSignal
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import androidx.annotation.RequiresApi
import kotlinx.coroutines.suspendCancellableCoroutine
import java.security.GeneralSecurityException
import java.security.KeyPairGenerator
import java.security.KeyStore
import java.security.PrivateKey
import java.security.ProviderException
import java.security.spec.ECGenParameterSpec
import kotlin.coroutines.resume

private const val KEY_STORE = "AndroidKeyStore"
private const val KEY_NAME = "quick-sign-in"
private const val CURVE = "secp256r1"
private const val WAY = "SHA256withECDSA"

class AndroidPhoneLock(
    private val context: Context,
) : PhoneLock {
    override val state: LockState
        get() = if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) LockState.NotPossible else readState()

    override fun createKey(): ByteArray? = if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) null else generate()

    override suspend fun sign(
        question: ByteArray,
        reason: String,
    ): Signature {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) return Signature.KeyGone
        val ready = prepare() ?: return Signature.KeyGone
        val opened = ask(ready, reason) ?: return Signature.Stopped

        return try {
            opened.update(question)
            Signature.Given(opened.sign())
        } catch (_: GeneralSecurityException) {
            Signature.KeyGone
        }
    }

    override fun removeKey() {
        try {
            openStore().deleteEntry(KEY_NAME)
        } catch (_: GeneralSecurityException) {
            return
        }
    }

    @RequiresApi(Build.VERSION_CODES.R)
    private fun readState(): LockState =
        when (
            context
                .getSystemService(
                    BiometricManager::class.java,
                )?.canAuthenticate(BIOMETRIC_STRONG or DEVICE_CREDENTIAL)
        ) {
            BiometricManager.BIOMETRIC_SUCCESS -> LockState.Ready
            null -> LockState.NotPossible
            else -> LockState.NoLock
        }

    @RequiresApi(Build.VERSION_CODES.R)
    private fun generate(): ByteArray? =
        try {
            KeyPairGenerator
                .getInstance(KeyProperties.KEY_ALGORITHM_EC, KEY_STORE)
                .apply { initialize(describeKey()) }
                .generateKeyPair()
                .public
                .encoded
        } catch (_: GeneralSecurityException) {
            null
        } catch (_: ProviderException) {
            null
        }

    @RequiresApi(Build.VERSION_CODES.R)
    private fun describeKey() =
        KeyGenParameterSpec
            .Builder(KEY_NAME, KeyProperties.PURPOSE_SIGN)
            .setAlgorithmParameterSpec(ECGenParameterSpec(CURVE))
            .setDigests(KeyProperties.DIGEST_SHA256)
            .setUserAuthenticationRequired(true)
            .setUserAuthenticationParameters(
                0,
                KeyProperties.AUTH_BIOMETRIC_STRONG or KeyProperties.AUTH_DEVICE_CREDENTIAL,
            ).build()

    private fun prepare(): java.security.Signature? =
        try {
            (openStore().getKey(KEY_NAME, null) as? PrivateKey)?.let { key ->
                java.security.Signature
                    .getInstance(WAY)
                    .apply { initSign(key) }
            }
        } catch (_: GeneralSecurityException) {
            null
        }

    private fun openStore(): KeyStore = KeyStore.getInstance(KEY_STORE).apply { load(null) }

    @RequiresApi(Build.VERSION_CODES.R)
    private suspend fun ask(
        signature: java.security.Signature,
        reason: String,
    ): java.security.Signature? =
        suspendCancellableCoroutine { waiting ->
            val stop = CancellationSignal()
            waiting.invokeOnCancellation { stop.cancel() }
            BiometricPrompt
                .Builder(context)
                .setTitle(reason)
                .setAllowedAuthenticators(BIOMETRIC_STRONG or DEVICE_CREDENTIAL)
                .build()
                .authenticate(
                    BiometricPrompt.CryptoObject(signature),
                    stop,
                    context.mainExecutor,
                    QuickAnswer { if (waiting.isActive) waiting.resume(it) },
                )
        }
}

@RequiresApi(Build.VERSION_CODES.P)
internal class QuickAnswer(
    private val onAnswer: (java.security.Signature?) -> Unit,
) : BiometricPrompt.AuthenticationCallback() {
    override fun onAuthenticationSucceeded(result: BiometricPrompt.AuthenticationResult) =
        onAnswer(result.cryptoObject?.signature)

    override fun onAuthenticationError(
        errorCode: Int,
        errString: CharSequence?,
    ) = onAnswer(null)
}
