// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Interfaces.Extension;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Newtonsoft.Json.Linq;
using static Codescene.VSExtension.Core.Consts.WebComponentConstants;

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    [Export(typeof(IAiPromptMessageRouter))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public sealed class AiPromptMessageRouter : IAiPromptMessageRouter
    {
        public const string FAILEDMESSAGE = "CodeScene could not build an AI prompt for this item.";
        public const string NOCHATMESSAGE = "The CodeScene prompt could not be typed into an AI chat, so it was copied to the clipboard. Paste it into your AI assistant.";
        public const string COPIEDMESSAGE = "CodeScene prompt copied to the clipboard. Paste it into your AI assistant.";

        private readonly AiPromptFactory _factory;
        private readonly IAiPromptHost _host;
        private readonly ISettingsProvider _settings;
        private readonly ITelemetryManager _telemetry;
        private readonly ILogger _logger;

        [ImportingConstructor]
        public AiPromptMessageRouter(AiPromptFactory factory, IAiPromptHost host, ISettingsProvider settings, ITelemetryManager telemetry, ILogger logger)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _telemetry = telemetry ?? throw new ArgumentNullException(nameof(telemetry));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<bool> TryRouteAsync(string messageType, JToken payload)
        {
            if (messageType != MessageTypes.OPENAICHAT && messageType != MessageTypes.COPYAIPROMPT)
            {
                return false;
            }

            try
            {
                await HandleAsync(messageType == MessageTypes.OPENAICHAT, payload?.ToObject<AiPromptPayload>()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error($"[ai-prompt] {messageType} failed", ex);
            }

            return true;
        }

        private static string CopyReason(bool sendToChat, bool useChat)
        {
            if (!sendToChat)
            {
                return AiPromptConstants.CopyReasons.REQUESTED;
            }

            return useChat ? AiPromptConstants.CopyReasons.NOCHAT : AiPromptConstants.CopyReasons.SETTING;
        }

        private async Task HandleAsync(bool sendToChat, AiPromptPayload payload)
        {
            var built = await _factory.BuildAsync(payload).ConfigureAwait(false);
            if (built.Failure != null)
            {
                await SendAsync(Constants.Telemetry.AIPROMPTFAILED, new Dictionary<string, object> { { "target", built.Target }, { "reason", built.Failure } }).ConfigureAwait(false);
                await _host.NotifyAsync(FAILEDMESSAGE).ConfigureAwait(false);
                return;
            }

            var useChat = sendToChat && _settings.AiPromptSendToChat != AiPromptConstants.SendToChat.CLIPBOARD;
            if (useChat && await _host.OpenChatAsync(built.Text).ConfigureAwait(false))
            {
                await SendAsync(Constants.Telemetry.AIPROMPTSENTTOCHAT, built.Telemetry()).ConfigureAwait(false);
                return;
            }

            await _host.CopyAsync(built.Text).ConfigureAwait(false);
            var data = built.Telemetry();
            data["reason"] = CopyReason(sendToChat, useChat);
            await SendAsync(Constants.Telemetry.AIPROMPTCOPIED, data).ConfigureAwait(false);
            await _host.NotifyAsync(useChat ? NOCHATMESSAGE : COPIEDMESSAGE).ConfigureAwait(false);
        }

        private async Task SendAsync(string eventName, Dictionary<string, object> data)
        {
            try
            {
                await _telemetry.SendTelemetryAsync(eventName, data).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Warn($"[ai-prompt] Could not send {eventName}: {ex.Message}");
            }
        }
    }
}
