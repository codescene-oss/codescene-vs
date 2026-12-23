// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Models.Cli.Telemetry;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Util
{
    public static class TelemetryUtils
    {
        private const string VsCommonSqmRelativePathTemplate = @"SOFTWARE\Wow6432Node\Microsoft\VSCommon\{0}\SQM";
        private const string OptInValueName = "OptIn";
        private const string InternalEnvironmentVariable = "X_CODESCENE_INTERNAL";
        private static readonly string[] FallbackVsCommonVersionFolders = { "18.0", "17.0" };

        private static bool? _telemetryEnabledOverrideForTests;

        internal static bool? TelemetryEnabledOverrideForTests
        {
            get => _telemetryEnabledOverrideForTests;
            set => _telemetryEnabledOverrideForTests = value;
        }

        public static string GetTelemetryEventJson(string eventName, string deviceId, string version, string editorVersion = null, Dictionary<string, object> additionalEventData = null)
        {
            return GetTelemetryEventJson(CreateTelemetryEvent(eventName, deviceId, version, editorVersion), additionalEventData, null);
        }

        public static TelemetryEvent CreateTelemetryEvent(string eventName, string deviceId, string version, string editorVersion = null)
        {
            return new TelemetryEvent
            {
                UserId = deviceId,
                EditorType = Constants.Telemetry.SOURCEIDE,
                EditorVersion = editorVersion,
                EventName = eventName,
                ExtensionVersion = version,
                Internal = InternalFlagFromEnvironment(),
            };
        }

        public static string GetTelemetryEventJson(TelemetryEvent telemetryEvent, Dictionary<string, object> additionalEventData, IReadOnlyList<string> repositoryPaths)
        {
            return Serialize(telemetryEvent, additionalEventData, repositoryPaths);
        }

        /// <summary>
        /// Parses an event built by <see cref="GetTelemetryEventJson(TelemetryEvent, Dictionary{string, object}, IReadOnlyList{string})"/>
        /// into the payload sent to cs-ide. Date-like strings such as event-time are kept exactly as built,
        /// instead of being read as dates and written back in another format.
        /// </summary>
        public static JToken ParseTelemetryEventPayload(string eventJson)
        {
            using (var reader = new JsonTextReader(new StringReader(eventJson)) { DateParseHandling = DateParseHandling.None })
            {
                return JToken.ReadFrom(reader);
            }
        }

        /// <summary>
        /// Checks if the user has opted in to the Visual Studio Customer Experience Improvement Program (VSCEIP) telemetry (enabled by default).
        /// This setting can be changed by the user via <c>Help > Privacy > Privacy Settings...</c> in Visual Studio.
        /// By relying on this official opt-in status, our extension respects the user's choice regarding telemetry.
        /// </summary>
        /// <remarks>
        /// Visual Studio stores telemetry opt-in under
        /// <c>HKEY_LOCAL_MACHINE\SOFTWARE\Wow6432Node\Microsoft\VSCommon\{major}.0\SQM</c>
        /// (for example <c>17.0</c> for VS 2022, <c>18.0</c> for newer releases), DWORD <c>OptIn</c>.
        /// The <paramref name="editorVersion"/> from the running VS instance (for example <c>18.1.1</c>) is mapped to that folder.
        ///
        /// Value meanings:
        /// - 1: User has opted in to telemetry collection (enabled)
        /// - 0: User has opted out of telemetry collection (disabled)
        ///
        /// For more information, see:
        /// https://learn.microsoft.com/en-us/visualstudio/ide/visual-studio-experience-improvement-program?view=vs-2022.
        /// </remarks>
        /// <param name="logger">Optional logger for diagnostics.</param>
        /// <param name="editorVersion">Running Visual Studio version (for example from <c>VSSPROPID_ReleaseVersion</c>).</param>
        /// <returns>True if telemetry is enabled (opted in); otherwise, false.</returns>
        public static bool IsTelemetryEnabled(ILogger logger = null, string editorVersion = null)
        {
            if (_telemetryEnabledOverrideForTests.HasValue)
            {
                return _telemetryEnabledOverrideForTests.Value;
            }

            try
            {
                var versionFolder = GetVsCommonRegistryVersionFolder(editorVersion);
                if (!string.IsNullOrEmpty(versionFolder) &&
                    TryReadTelemetryOptIn(versionFolder, out var enabledForRunningVersion))
                {
                    return enabledForRunningVersion;
                }

                if (!string.IsNullOrEmpty(editorVersion))
                {
                    logger?.Debug($"Telemetry opt-in registry key not found for VS {versionFolder ?? editorVersion}.");
                    return false;
                }

                foreach (var fallbackFolder in FallbackVsCommonVersionFolders)
                {
                    if (TryReadTelemetryOptIn(fallbackFolder, out var enabled))
                    {
                        return enabled;
                    }
                }

                return false;
            }
            catch (Exception e)
            {
                logger?.Debug($"Unable to check if telemetry is enabled: {e.Message}. Defaulting to false.");
                return false;
            }
        }

        /// <summary>
        /// Gets the operating system platform in the vocabulary the other IDE extensions send (Node's <c>process.platform</c>).
        /// Visual Studio runs on Windows only.
        /// </summary>
        public static string ProcessPlatform() => "win32";

        /// <summary>
        /// Gets the CPU architecture of the Visual Studio process in the vocabulary the other IDE extensions send (Node's <c>process.arch</c>).
        /// </summary>
        /// <returns>The architecture, for example <c>x64</c> or <c>arm64</c>.</returns>
        public static string ProcessArch() => ProcessArch(RuntimeInformation.ProcessArchitecture);

        public static bool? InternalFlagFromEnvironment()
        {
            return InternalFlag(Environment.GetEnvironmentVariable(InternalEnvironmentVariable));
        }

        internal static string ProcessArch(Architecture architecture)
        {
            switch (architecture)
            {
                case Architecture.X64:
                    return "x64";
                case Architecture.X86:
                    return "ia32";
                case Architecture.Arm64:
                    return "arm64";
                case Architecture.Arm:
                    return "arm";
                default:
                    return architecture.ToString().ToLowerInvariant();
            }
        }

        internal static bool? InternalFlag(string environmentValue)
        {
            return !string.IsNullOrWhiteSpace(environmentValue) ? true : null;
        }

        internal static string GetVsCommonRegistryVersionFolder(string editorVersion)
        {
            if (string.IsNullOrWhiteSpace(editorVersion))
            {
                return null;
            }

            var parts = editorVersion.Split('.');
            if (parts.Length == 0)
            {
                return null;
            }

            if (!int.TryParse(parts[0], out var major))
            {
                return null;
            }

            if (major < 1)
            {
                return null;
            }

            return $"{major}.0";
        }

        private static bool TryReadTelemetryOptIn(string vsCommonVersionFolder, out bool enabled)
        {
            enabled = false;
            var keyPath = string.Format(VsCommonSqmRelativePathTemplate, vsCommonVersionFolder);
            using (var key = Registry.LocalMachine.OpenSubKey(keyPath))
            {
                if (key == null)
                {
                    return false;
                }

                var optInValue = key.GetValue(OptInValueName);
                enabled = optInValue is int intVal && intVal == 1;
                return true;
            }
        }

        private static string Serialize(TelemetryEvent telemetryEvent, Dictionary<string, object> additionalProps, IReadOnlyList<string> repositoryPaths)
        {
            try
            {
                var jObject = JObject.FromObject(telemetryEvent);

                if (additionalProps != null)
                {
                    foreach (var kvp in additionalProps)
                    {
                        jObject[kvp.Key] = JToken.FromObject(kvp.Value);
                    }
                }

                TelemetryDataSanitizer.SanitizeJObject(jObject);

                if (repositoryPaths != null && repositoryPaths.Count > 0)
                {
                    jObject[Constants.Telemetry.REPOSITORYPATHS] = JArray.FromObject(repositoryPaths);
                }

                return jObject.ToString(Formatting.None);
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
