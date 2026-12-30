import groovy.json.JsonOutput
import groovy.json.JsonSlurper
import org.gradle.api.tasks.testing.logging.TestExceptionFormat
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

val builtInSettings =
  tasks.register("builtInSettings") {
    val declared = config.dir("settings").asFileTree.matching { include("**/*.json") }
    val values = layout.buildDirectory.file("built-in/settings.json")
    inputs.files(declared)
    outputs.file(values)
    doLast {
      val open =
        declared.files
          .flatMap { JsonSlurper().parse(it) as List<*> }
          .map { it as Map<*, *> }
          .filter { it["audience"] == "Everyone" }
      values.get().asFile.writeText(JsonOutput.toJson(open.associate { it["key"] to it["default"] }))
    }
  }

val appFile =
  tasks.register("appFile") {
    val source = config.file("app.json")
    val address = providers.environmentVariable("SERVER_ADDRESS")
    val written = layout.buildDirectory.file("app-file/app.json")
    inputs.file(source)
    inputs.property("address", address).optional(true)
    outputs.file(written)
    doLast {
      val details = JsonSlurper().parse(source.asFile) as Map<*, *>
      written.get().asFile.writeText(
        JsonOutput.toJson(details + ("server" to address.getOrElse(details["server"] as String))),
      )
    }
  }

val gatherResources =
  tasks.register<Sync>("gatherResources") {
    into(layout.buildDirectory.dir("gathered-resources"))
    from(layout.settingsDirectory.dir("app-resources"))
    into("files") {
      from(config) {
        include(
          "branding.json",
          "privacy.json",
          "design.json",
          "icons.json",
          "reports.json",
          "waiting.json",
          "danger-types.json",
          "languages/*.json",
          "agreements/**",
        )
      }
      from(listLanguages)
      from(builtInSettings)
      from(appFile)
    }
  }

val phoneSamples =
  tasks.register("phoneSamples") {
    val samples =
      layout.settingsDirectory
        .dir("../tests/phone-samples")
        .asFileTree
        .matching { include("*.json") }
    val written = layout.buildDirectory.dir("phone-samples")
    inputs.files(samples)
    outputs.dir(written)
    doLast {
      val quotes = "\"".repeat(3)
      val entries =
        samples.files.sorted().joinToString(",\n") {
          "\"${it.nameWithoutExtension}\" to $quotes${it.readText()}$quotes"
        }
      written.get().file("PhoneSamples.kt").asFile.writeText(
        "package platform.app\n\ninternal val phoneSamples = mapOf(\n$entries\n)\n",
      )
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
      implementation(libs.datetime)
      implementation(libs.serialization.json)
      implementation(libs.io.core)
      implementation(libs.ktor.core)
      implementation(libs.ktor.json)
      implementation(libs.ktor.content)
    }
    androidMain.dependencies {
      implementation(libs.ktor.android)
      implementation(libs.activity.compose)
      implementation(libs.play.services.maps)
      implementation(libs.play.services.location)
      implementation(libs.camera.camera2)
      implementation(libs.camera.lifecycle)
      implementation(libs.camera.video)
    }
    iosMain.dependencies { implementation(libs.ktor.ios) }
    commonTest { kotlin.srcDir(phoneSamples) }
    commonTest.dependencies {
      implementation(kotlin("test"))
      implementation(libs.compose.ui.test)
      implementation(libs.coroutines.test)
      implementation(libs.ktor.mock)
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

tasks.withType<AbstractTestTask>().configureEach {
  testLogging { exceptionFormat = TestExceptionFormat.FULL }
}

tasks.matching { it.name.contains("lint", ignoreCase = true) && it.name.contains("HostTest") }.configureEach {
  dependsOn(phoneSamples)
}
