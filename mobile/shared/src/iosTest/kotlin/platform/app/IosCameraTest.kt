package platform.app

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.resetMain
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.test.setMain
import kotlinx.io.files.Path
import platform.app.reporting.IosCamera
import platform.app.reporting.ShotKind
import platform.app.reporting.ShotResult
import kotlin.test.AfterTest
import kotlin.test.BeforeTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalCoroutinesApi::class)
class IosCameraTest {
    @BeforeTest
    fun start() = Dispatchers.setMain(StandardTestDispatcher())

    @AfterTest
    fun end() = Dispatchers.resetMain()

    private suspend fun IosCamera.take(kind: ShotKind = ShotKind.Picture) = take(kind, Path("shot"), 10.seconds)

    @Test
    fun a_phone_without_a_camera_or_a_right_says_so() =
        runTest {
            assertEquals(emptySet(), IosCamera(isThere = { false }).kinds)
            assertEquals(ShotResult.NotPossible, IosCamera(isThere = { false }).take())
            assertEquals(ShotResult.NotAllowed, IosCamera(isThere = { true }, askRight = { false }).take())
            assertEquals(
                ShotResult.NotPossible,
                IosCamera(isThere = { true }, askRight = { true }).take(ShotKind.Video),
            )
            assertEquals(
                ShotResult.NotPossible,
                IosCamera(isThere = { true }, askRight = { true }, findScreen = { null }).take(),
            )
        }
}
