import groovy.json.JsonOutput
import groovy.json.JsonSlurper
import org.jetbrains.kotlin.gradle.dsl.JvmTarget

plugins {
  alias(libs.plugins.kotlin.multiplatform)
  alias(libs.plugins.kotlin.compose)
  alias(libs.plugins.kotlin.serialization)
  alias(libs.plugins.android.library)
  alias(libs.plugins.compose)
  alias(libs.plugins.kover)
}

val config = layout.settingsDirectory.dir("../config")

val listLanguages =
  tasks.register("listLanguages") {
    val languages = config.dir("languages").asFileTree.matching { include("*.json") }
    val list = layout.buildDirectory.file("language-list/languages.json")
    inputs.files(languages)
    outputs.file(list)
    doLast {
      list.get().asFile.writeText(JsonOutput.toJson(languages.files.map { it.nameWithoutExtension }.sorted()))
    }
  }

val gatherResources =
  tasks.register<Sync>("gatherResources") {
    into(layout.buildDirectory.dir("gathered-resources"))
    from(layout.settingsDirectory.dir("app-resources"))
    into("files") {
      from(config) { include("branding.json", "theme.json", "languages/*.json") }
      from(listLanguages)
    }
  }

kotlin {
  android {
    namespace = "platform.app"
    compileSdk {
      version =
        release(
          libs.versions.compileSdk
            .get()
            .toInt(),
        ) {
          minorApiLevel =
            libs.versions.compileSdkMinor
              .get()
              .toInt()
        }
    }
    minSdk =
      libs.versions.minSdk
        .get()
        .toInt()
    compilerOptions { jvmTarget = JvmTarget.fromTarget(libs.versions.jvm.get()) }
    androidResources { enable = true }
    withHostTest { isIncludeAndroidResources = true }
  }

  listOf(iosArm64(), iosSimulatorArm64()).forEach { target ->
    target.binaries.framework {
      baseName = "Shared"
      isStatic = true
    }
  }

  compilerOptions {
    allWarningsAsErrors = true
    freeCompilerArgs.add("-Xexpect-actual-classes")
  }

  sourceSets {
    commonMain.dependencies {
      implementation(libs.compose.runtime)
      implementation(libs.compose.foundation)
      implementation(libs.compose.material3)
      implementation(libs.compose.ui)
      implementation(libs.compose.resources)
      implementation(libs.coroutines.core)
      implementation(libs.serialization.json)
    }
    commonTest.dependencies {
      implementation(kotlin("test"))
      implementation(libs.compose.ui.test)
      implementation(libs.coroutines.test)
    }
    getByName("androidHostTest").dependencies {
      implementation(libs.robolectric)
      implementation(libs.junit)
      implementation(libs.android.compose.test.manifest)
    }
  }
}

compose.resources {
  packageOfResClass = "platform.app.resources"
  customDirectory("commonMain", layout.dir(gatherResources.map { it.destinationDir }))
}

val limits = JsonSlurper().parse(rootDir.resolve("../config/test-limits.json")) as Map<*, *>

kover {
  reports {
    filters { excludes { classes("platform.app.resources.*") } }
    verify { rule { minBound(limits["minimumLineCoverage"] as Int) } }
  }
}
