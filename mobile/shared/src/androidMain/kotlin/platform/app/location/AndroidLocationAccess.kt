package platform.app.location

import android.Manifest
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.result.ActivityResultLauncher
import androidx.activity.result.contract.ActivityResultContracts
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

class AndroidLocationAccess(
    private val context: Context,
) : LocationAccess {
    private var launcher: ActivityResultLauncher<Array<String>>? = null
    private var wasRefused = false
    private val current = MutableStateFlow(read())

    override val state: StateFlow<Access> = current.asStateFlow()

    fun attach(activity: ComponentActivity) {
        val next =
            activity.registerForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) {
                wasRefused = PERMISSIONS.none(activity::shouldShowRequestPermissionRationale)
                refresh()
            }
        launcher = next
    }

    override fun refresh() {
        current.value = read()
    }

    override fun ask() {
        launcher?.launch(PERMISSIONS)
    }

    override fun openPhoneSettings() =
        context.startActivity(
            Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", context.packageName, null))
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
        )

    private fun read(): Access =
        when {
            isGiven(Manifest.permission.ACCESS_FINE_LOCATION) -> Access.Exact
            isGiven(Manifest.permission.ACCESS_COARSE_LOCATION) -> Access.Rough
            wasRefused -> Access.Refused
            else -> Access.NotAsked
        }

    private fun isGiven(permission: String): Boolean =
        context.checkSelfPermission(permission) == PackageManager.PERMISSION_GRANTED

    private companion object {
        val PERMISSIONS =
            arrayOf(Manifest.permission.ACCESS_FINE_LOCATION, Manifest.permission.ACCESS_COARSE_LOCATION)
    }
}
