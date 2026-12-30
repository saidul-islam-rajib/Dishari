package platform.app

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.alloc
import kotlinx.cinterop.memScoped
import kotlinx.cinterop.ptr
import kotlinx.cinterop.toKString
import platform.posix.uname
import platform.posix.utsname

private const val MAKER = "Apple"

@OptIn(ExperimentalForeignApi::class)
internal fun readModel(): String? =
    memScoped {
        val facts = alloc<utsname>()
        if (uname(facts.ptr) == 0) nameModel(MAKER, facts.machine.toKString()) else null
    }
