package platform.app.emergency

import android.view.KeyEvent
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableSharedFlow

class AndroidVolumeKeys : VolumeKeys {
    private val pressed = MutableSharedFlow<Unit>(extraBufferCapacity = 16)

    override val exist = true

    override val presses: Flow<Unit> = pressed

    fun take(event: KeyEvent) {
        if (event.keyCode == KeyEvent.KEYCODE_VOLUME_DOWN && event.repeatCount == 0) pressed.tryEmit(Unit)
    }
}
