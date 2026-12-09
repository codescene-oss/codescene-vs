// Copyright (c) CodeScene. All rights reserved.

using System;
using System.ComponentModel.Composition;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Codescene.VSExtension.Core.Models.Cli.Rpc;
using Codescene.VSExtension.Core.Util;

namespace Codescene.VSExtension.Core.Application.Telemetry
{
    [Export(typeof(ITelemetryContextProvider))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public class TelemetryContextProvider : ITelemetryContextProvider
    {
        private readonly ILogger _logger;
        private readonly IExtensionMetadataProvider _extensionMetadataProvider;
        private readonly ISettingsProvider _settingsProvider;

        [ImportingConstructor]
        public TelemetryContextProvider(
            ILogger logger,
            IExtensionMetadataProvider extensionMetadataProvider,
            [Import(AllowDefault = true)] ISettingsProvider settingsProvider = null)
        {
            _logger = logger;
            _extensionMetadataProvider = extensionMetadataProvider;
            _settingsProvider = settingsProvider;
        }

        public string SessionId { get; } = Guid.NewGuid().ToString();

        public bool IsTelemetryAllowed()
        {
            if (TelemetryUtils.TelemetryEnabledOverrideForTests.HasValue)
            {
                return TelemetryUtils.TelemetryEnabledOverrideForTests.Value;
            }

            if (_settingsProvider != null && !_settingsProvider.EnableTelemetry)
            {
                return false;
            }

            return TelemetryUtils.IsTelemetryEnabled(_logger, _extensionMetadataProvider.GetEditorVersion());
        }

        public TelemetryContextParams Current()
        {
            return new TelemetryContextParams
            {
                EditorType = Constants.Telemetry.SOURCEIDE,
                EditorVersion = _extensionMetadataProvider.GetEditorVersion() ?? string.Empty,
                ExtensionVersion = _extensionMetadataProvider.GetVersion() ?? string.Empty,
                SessionId = SessionId,
                Internal = TelemetryUtils.InternalFlagFromEnvironment(),
                TelemetryEnabled = IsTelemetryAllowed(),
            };
        }
    }
}
