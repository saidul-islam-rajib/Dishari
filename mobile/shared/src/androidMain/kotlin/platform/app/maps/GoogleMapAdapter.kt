package platform.app.maps

import android.annotation.SuppressLint
import android.content.Context
import android.content.pm.PackageManager
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.asAndroidBitmap
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.viewinterop.AndroidView
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.compose.LocalLifecycleOwner
import com.google.android.gms.common.ConnectionResult
import com.google.android.gms.common.GoogleApiAvailability
import com.google.android.gms.maps.CameraUpdateFactory
import com.google.android.gms.maps.GoogleMap
import com.google.android.gms.maps.MapView
import com.google.android.gms.maps.model.BitmapDescriptorFactory
import com.google.android.gms.maps.model.LatLng
import com.google.android.gms.maps.model.MapColorScheme
import com.google.android.gms.maps.model.MarkerOptions

private const val MIDDLE = 0.5f

class GoogleMapAdapter(
    private val context: Context,
    private val key: String = readKey(context),
    private val hasGoogle: () -> Boolean = { hasGoogleServices(context) },
) : MapAdapter {
    override fun findProblem(): String? =
        when {
            key.isBlank() -> "app.map_no_key"
            !hasGoogle() -> "app.map_no_google"
            else -> null
        }

    @Composable
    override fun Show(
        setUp: MapSetUp,
        onMove: (MapPlace) -> Unit,
        modifier: Modifier,
    ) {
        val context = LocalContext.current
        val move by rememberUpdatedState(onMove)
        val view = remember { MapView(context) }
        val lifecycle = LocalLifecycleOwner.current.lifecycle

        DisposableEffect(lifecycle, view) {
            val steps = LifecycleEventObserver { _, event -> view.follow(event) }
            lifecycle.addObserver(steps)
            view.getMapAsync { map -> map.start(setUp.place) { move(it) } }

            onDispose {
                lifecycle.removeObserver(steps)
                view.close(lifecycle.currentState)
            }
        }
        AndroidView({ view }, modifier, update = { it.getMapAsync { map -> map.show(setUp, it) } })
    }

    private companion object {
        const val KEY = "com.google.android.geo.API_KEY"

        fun readKey(context: Context): String =
            context.packageManager
                .getApplicationInfo(context.packageName, PackageManager.GET_META_DATA)
                .metaData
                ?.getString(KEY)
                .orEmpty()

        fun hasGoogleServices(context: Context): Boolean =
            GoogleApiAvailability.getInstance().isGooglePlayServicesAvailable(context) == ConnectionResult.SUCCESS
    }
}

private fun MapView.follow(event: Lifecycle.Event) {
    when (event) {
        Lifecycle.Event.ON_CREATE -> onCreate(null)
        Lifecycle.Event.ON_START -> onStart()
        Lifecycle.Event.ON_RESUME -> onResume()
        Lifecycle.Event.ON_PAUSE -> onPause()
        Lifecycle.Event.ON_STOP -> onStop()
        Lifecycle.Event.ON_DESTROY -> onDestroy()
        else -> Unit
    }
}

private fun MapView.close(state: Lifecycle.State) {
    if (state.isAtLeast(Lifecycle.State.RESUMED)) onPause()
    if (state.isAtLeast(Lifecycle.State.STARTED)) onStop()
    if (state.isAtLeast(Lifecycle.State.CREATED)) onDestroy()
}

private fun GoogleMap.start(
    place: MapPlace,
    onMove: (MapPlace) -> Unit,
) {
    moveCamera(CameraUpdateFactory.newLatLngZoom(LatLng(place.latitude, place.longitude), place.zoom.toFloat()))
    setOnCameraIdleListener {
        val seen = cameraPosition
        onMove(MapPlace(seen.target.latitude, seen.target.longitude, seen.zoom.toDouble()))
    }
}

@SuppressLint("MissingPermission")
private fun GoogleMap.show(
    setUp: MapSetUp,
    view: MapView,
) {
    isMyLocationEnabled = setUp.showsPerson
    mapColorScheme = if (setUp.isDark) MapColorScheme.DARK else MapColorScheme.LIGHT
    if (setUp.follows) animateCamera(CameraUpdateFactory.newLatLng(LatLng(setUp.place.latitude, setUp.place.longitude)))
    val shown = setUp.points to setUp.signs
    if (view.tag == shown) return
    view.tag = shown
    clear()
    val signs = setUp.signs.mapValues { (_, sign) -> BitmapDescriptorFactory.fromBitmap(sign.asAndroidBitmap()) }
    setUp.points.forEach {
        addMarker(
            MarkerOptions()
                .position(LatLng(it.latitude, it.longitude))
                .title(it.title)
                .icon(signs[it.type])
                .anchor(MIDDLE, MIDDLE),
        )
    }
}
