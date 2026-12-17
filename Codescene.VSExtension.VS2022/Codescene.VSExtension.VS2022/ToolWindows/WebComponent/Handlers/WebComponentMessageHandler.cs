// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.AiPrompt;
using Codescene.VSExtension.Core.Interfaces.Auth;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Codescene.VSExtension.Core.Models;
using Codescene.VSExtension.Core.Models.WebComponent.Model;
using Codescene.VSExtension.Core.Util;
using Codescene.VSExtension.VS2022.Application.ErrorHandling;
using Codescene.VSExtension.VS2022.Application.Services;
using Codescene.VSExtension.VS2022.Options;
using Codescene.VSExtension.VS2022.ToolWindows.WebComponent.Models;
using Codescene.VSExtension.VS2022.Util;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Shell;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static Codescene.VSExtension.Core.Consts.WebComponentConstants;

namespace Codescene.VSExtension.VS2022.ToolWindows.WebComponent.Handlers;

internal class WebComponentMessageHandler
{
    private readonly WebComponentUserControl _control;

    private ILogger _logger;

    private IAuthMessageRouter _authRouter;

    private IObjectivesMessageRouter _objectivesRouter;

    private IAiPromptMessageRouter _aiPromptRouter;

    private ShowDocumentationHandler _showDocsHandler;

    public WebComponentMessageHandler(WebComponentUserControl control)
    {
        _control = control;
    }

    /// <summary>
    /// Handles messages sent from the WebView component to the native Visual Studio extension.
    /// Processes different message types by dispatching to the appropriate handler services.
    /// </summary>
    public async Task HandleAsync(string message)
    {
        _logger ??= await VS.GetMefServiceAsync<ILogger>();

        MessageObj<JToken> msgObject;
        try
        {
            msgObject = JsonConvert.DeserializeObject<MessageObj<JToken>>(message);
        }
        catch (Exception ex)
        {
            _logger.Error("Unable to process webview message. Deserialization failed.", ex);
            return;
        }

        _logger.Debug($"Received message from webview: '{msgObject?.MessageType}'.");

        if (await TryRouteToFeatureAsync(msgObject?.MessageType, msgObject?.Payload))
        {
            return;
        }

        await ProcessMessageAsync(msgObject, _logger);
    }

    private async Task<bool> TryRouteToFeatureAsync(string messageType, JToken payload)
    {
        _authRouter ??= await VS.GetMefServiceAsync<IAuthMessageRouter>();
        _objectivesRouter ??= await VS.GetMefServiceAsync<IObjectivesMessageRouter>();
        _aiPromptRouter ??= await VS.GetMefServiceAsync<IAiPromptMessageRouter>();

        var routes = new Func<Task<bool>>[]
        {
            () => _authRouter.TryRouteAsync(messageType, payload),
            () => _objectivesRouter.TryRouteAsync(messageType, payload),
            () => _aiPromptRouter.TryRouteAsync(messageType, payload),
        };
        foreach (var route in routes)
        {
            if (await route())
            {
                return true;
            }
        }

        return false;
    }

    private async Task ProcessMessageAsync(MessageObj<JToken> msgObject, ILogger logger)
    {
        if (msgObject?.MessageType == null)
        {
            logger.Debug("Unable to process webview message: missing MessageType.");
            return;
        }

        logger.Debug($"Handling '{msgObject.MessageType}' message.");

        try
        {
            switch (msgObject.MessageType)
            {
                case MessageTypes.INIT:
                    await HandleInitAsync(msgObject, logger);
                    break;

                case MessageTypes.GOTOFUNCTIONLOCATION:
                    await HandleGotoFunctionLocationAsync(msgObject, logger);
                    break;

                case MessageTypes.OPENDOCSFORFUNCTION:
                    await HandleOpenDocsForFunctionAsync(msgObject);
                    break;

                case MessageTypes.OPENSETTINGS:
                    await HandleOpenSettingsAsync();
                    break;

                case MessageTypes.SHOWLOGOUTPUT:
                    await HandleOpenLogOutputAsync();
                    break;
                default:
                    await HandleUnmatchedMessageAsync(msgObject, logger);
                    break;
            }
        }
        catch (Exception e)
        {
            _logger.Error($"Unable to handle '{msgObject.MessageType}'", e);
        }
    }

    private async Task HandleInitAsync(MessageObj<JToken> msgObject, ILogger logger)
    {
        var source = msgObject.Payload?.ToString();
        if (string.IsNullOrEmpty(source))
        {
            return;
        }

        logger.Debug($"Webview '{source}' is ready to take messages.");

        // Mark the window as initialized, which will process any pending messages
        await _control.MarkAsInitializedAsync();

        if (source == ViewTypes.HOME || source == ViewTypes.AUTH)
        {
            await CodeSceneToolWindow.UpdateViewAsync();
        }
    }

    private async Task HandleGotoFunctionLocationAsync(MessageObj<JToken> msgObject, ILogger logger)
    {
        var payload = msgObject.Payload.ToObject<GotoFunctionLocationPayload>();
        var startLine = payload.Fn?.Range?.StartLine ?? 1;  // When opening files without focus on specific line, Fn is null.

        await DocumentNavigator.OpenFileAndGoToLineAsync(
            payload.FileName,
            startLine,
            logger);
    }

    private async Task HandleOpenDocsForFunctionAsync(MessageObj<JToken> msgObject)
    {
        var payload = msgObject.Payload.ToObject<OpenDocsForFunctionPayload>();
        _logger.Debug($"Opening '{payload.DocType}'...");
        _showDocsHandler ??= await VS.GetMefServiceAsync<ShowDocumentationHandler>();

        await _showDocsHandler.HandleAsync(
        new ShowDocumentationModel(
            payload.FileName,
            payload.DocType,
            payload.Fn?.Name,
            payload.Fn?.Range),
        DocsEntryPoint.CodeHealthDetails);
    }

    private async Task HandleUnmatchedMessageAsync(MessageObj<JToken> msgObject, ILogger logger)
    {
        if (msgObject.MessageType == MessageTypes.STOPANALYSIS)
        {
            await SetAutomaticAnalysisAsync(false);
            return;
        }

        if (msgObject.MessageType == MessageTypes.STARTANALYSIS)
        {
            await SetAutomaticAnalysisAsync(true);
            return;
        }

        logger.Debug($"Unknown message type: {msgObject.MessageType}");
    }

    private async Task HandleOpenSettingsAsync()
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
        await VS.Settings.OpenAsync<OptionsProvider.GeneralOptions>();

        SendTelemetry(Constants.Telemetry.OPENSETTINGS);
    }

    private async Task SetAutomaticAnalysisAsync(bool enabled)
    {
        var general = General.Instance;
        general.EnableAutomaticAnalysis = enabled;
        await general.SaveAsync();
    }

    private async Task HandleOpenLogOutputAsync()
    {
        var outputPaneManager = await VS.GetMefServiceAsync<OutputPaneManager>();
        await outputPaneManager.ShowAsync();
    }

    private void SendTelemetry(string eventName, Dictionary<string, object> additionalData = null)
    {
        var package = VS2022Package.Instance;
        if (package == null)
        {
            return;
        }

        package.JoinableTaskFactory.RunAsync(async () =>
        {
            var telemetryManager = await VS.GetMefServiceAsync<ITelemetryManager>();
            await telemetryManager.SendTelemetryAsync(eventName, additionalData, cancellationToken: package.PackageDisposalToken);
        }).FileAndForget("WebComponentMessageHandler/HandleMessage");
    }
}
