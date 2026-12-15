// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Agent;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Codescene.VSExtension.Core.Util;
using Codescene.VSExtension.VS2022.Application.ErrorHandling;
using Codescene.VSExtension.VS2022.Application.Services;
using Codescene.VSExtension.VS2022.Handlers;
using Codescene.VSExtension.VS2022.Notices;
using Codescene.VSExtension.VS2022.Options;
using Codescene.VSExtension.VS2022.ToolWindows.WebComponent;
using Community.VisualStudio.Toolkit;
using EnvDTE;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using CodeSceneConstants = Codescene.VSExtension.Core.Consts.Constants;
using Task = System.Threading.Tasks.Task;

namespace Codescene.VSExtension.VS2022;

[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[Guid(PackageGuids.CodesceneExtensionString)]
[ProvideMenuResource("Menus.ctmenu", 1)]
[ProvideAutoLoad(UIContextGuids80.SolutionExists, PackageAutoLoadFlags.BackgroundLoad)]
[ProvideAutoLoad(UIContextGuids80.NoSolution, PackageAutoLoadFlags.BackgroundLoad)]

[ProvideOptionPage(typeof(OptionsProvider.GeneralOptions), "Codescene", "General", 0, 0, true, SupportsProfiles = true)]

[ProvideToolWindow(typeof(AceToolWindow.Pane), Style = VsDockStyle.Linked, Window = WindowGuids.SolutionExplorer, Transient = true)]
[ProvideToolWindow(typeof(CodeSmellDocumentationWindow.Pane), Style = VsDockStyle.Linked, Window = WindowGuids.SolutionExplorer, Transient = true)]
[ProvideToolWindow(typeof(CodeSceneToolWindow.Pane), Style = VsDockStyle.Tabbed, Window = WindowGuids.SolutionExplorer)]
public sealed class VS2022Package : ToolkitPackage
{
    private readonly AsyncManualResetEvent _initialized = new AsyncManualResetEvent();
    private ILogger _logger;
    private SolutionEventsHandler _solutionEventsHandler;
    private IAsyncTaskScheduler _scheduler;
    private IIdeServerClient _ideServerClient;
    private AgentAvailabilityBinder _agentAvailabilityBinder;

    public static VS2022Package Instance { get; private set; }

    public CancellationToken PackageDisposalToken => DisposalToken;

    internal Task WaitForInitializationAsync() => _initialized.WaitAsync();

    protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
    {
        Instance = this;

        try
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            // Tool windows
            this.RegisterToolWindows();

            // Wait for shell to be fully initialized before proceeding
            var shellWait = System.Diagnostics.Stopwatch.StartNew();
            await WaitForShellInitializationAsync(cancellationToken);

            // Logging
            await InitializeLoggerPaneAsync();
            _logger = await GetServiceAsync<ILogger>();
            _logger.Info($"Visual Studio shell was ready after {shellWait.ElapsedMilliseconds} ms.");
            SubscribeToGlobalExceptionHandlers();

            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            // Commands
            await this.RegisterCommandsAsync();

            await CheckCliFileAsync();
            await GetServiceAsync<CodeHealthMonitorBinder>();
            await GetServiceAsync<Codescene.VSExtension.VS2022.Application.Auth.AuthFeatureBinder>();
            await GetServiceAsync<Codescene.VSExtension.VS2022.Application.Objectives.ObjectivesFeatureBinder>();
            JoinableTaskFactory.RunAsync(() => StartIdeServerAsync(cancellationToken)).FileAndForget("VS2022Package/StartIdeServer");
            JoinableTaskFactory.RunAsync(ShowTelemetryNoticeAsync).FileAndForget("VS2022Package/TelemetryNotice");

            // Subscribe on active document change event
            await SubscribeOnActiveWindowChangeAsync();

            // Hide Windows
            await HideOpenedWindowsAsync();

            // Solution events handler
            await InitializeSolutionEventsHandlerAsync();

            // File-based cache storage for CLI
            await InitializeCacheStorageServiceAsync();

            // Initialize agent availability binder
            await InitializeAgentAvailabilityBinderAsync();

            _scheduler = await VS.GetMefServiceAsync<IAsyncTaskScheduler>();

            JoinableTaskFactory.RunAsync(() => SendTelemetryAsync(CodeSceneConstants.Telemetry.SESSIONSTARTED, DisposalToken)).FileAndForget("VS2022Package/SendTelemetry");
            General.SettingsSaved += OnGeneralSettingsSaved;
        }
        catch (Exception e)
        {
            await LogInitializationFailureAsync(e);
            System.Diagnostics.Debug.Fail($"VS2022Package.InitializeAsync failed for CodeScene Extension: {e}");
        }
        finally
        {
            _initialized.Set();
        }
    }

    protected override void Dispose(bool disposing)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (disposing)
        {
            General.SettingsSaved -= OnGeneralSettingsSaved;
            EndTelemetrySession();
            UnsubscribeFromGlobalExceptionHandlers();
            _solutionEventsHandler?.Dispose();
            (_scheduler as IDisposable)?.Dispose();
            _ideServerClient?.Dispose();
            _agentAvailabilityBinder?.Unsubscribe();

            var agentProcessTracker = JoinableTaskFactory.Run(() => VS.GetMefServiceAsync<IAgentProcessTracker>());
            agentProcessTracker?.KillAll();

            var orchestrator = JoinableTaskFactory.Run(() => VS.GetMefServiceAsync<Core.Interfaces.Refactoring.IRefactoringOrchestrator>());
            orchestrator?.Cancel();
        }

        base.Dispose(disposing);
    }

    private async Task InitializeCacheStorageServiceAsync()
    {
        var cacheManager = await VS.GetMefServiceAsync<ICacheStorageService>();
        await cacheManager.InitializeAsync();
    }

    private async Task InitializeAgentAvailabilityBinderAsync()
    {
        _agentAvailabilityBinder = await GetServiceAsync<AgentAvailabilityBinder>();
    }

    private void EndTelemetrySession()
    {
        try
        {
            JoinableTaskFactory.Run(async () =>
            {
                var telemetryManager = await VS.GetMefServiceAsync<ITelemetryManager>();
                if (telemetryManager != null)
                {
                    await telemetryManager.EndSessionAsync(TimeSpan.FromSeconds(3));
                }
            });
        }
        catch (Exception ex)
        {
            _logger?.Debug($"Unable to end telemetry session: {ex.Message}");
        }
    }

    private void OnGeneralSettingsSaved(object sender, EventArgs e) => JoinableTaskFactory.RunAsync(() => SendTelemetryAsync(CodeSceneConstants.Telemetry.SESSIONSTARTED, DisposalToken)).FileAndForget("VS2022Package/SessionStartedOnSettingsSaved");

    private async Task SendTelemetryAsync(string eventName, CancellationToken cancellationToken = default)
    {
        var telemetryManager = await VS.GetMefServiceAsync<ITelemetryManager>();
        if (telemetryManager != null)
        {
            await telemetryManager.SendTelemetryAsync(eventName, cancellationToken: cancellationToken);
        }
    }

    private async Task LogInitializationFailureAsync(Exception e)
    {
        try
        {
            _logger ??= await VS.GetMefServiceAsync<ILogger>();
            _logger?.Error("CodeScene extension failed to initialize", e);
        }
        catch (Exception logError)
        {
            System.Diagnostics.Debug.WriteLine($"Could not log CodeScene initialization failure: {logError}");
        }
    }

    private async Task WaitForShellInitializationAsync(CancellationToken cancellationToken)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        if (VsShellUtilities.ShellIsInitialized)
        {
            return; // Shell is already initialized
        }

        // If not initialized, wait for it using a simple polling approach
        const int maxWaitTimeMs = 120000; // 120 seconds max wait (2 min)
        const int pollIntervalMs = 1000;   // Check every 1s
        var elapsedMs = 0;

        while (!VsShellUtilities.ShellIsInitialized && elapsedMs < maxWaitTimeMs)
        {
            await Task.Delay(pollIntervalMs, cancellationToken);
            elapsedMs += pollIntervalMs;
        }

        if (!VsShellUtilities.ShellIsInitialized)
        {
            throw new TimeoutException("Visual Studio shell failed to initialize within the expected time.");
        }
    }

    private async Task InitializeSolutionEventsHandlerAsync()
    {
        _solutionEventsHandler = new SolutionEventsHandler();
        await _solutionEventsHandler.InitializeAsync(this);
    }

    private async Task HideOpenedWindowsAsync()
    {
        await AceToolWindow.HideAsync();
    }

    private async Task<T> GetServiceAsync<T>()
    {
        if (await GetServiceAsync(typeof(SComponentModel)) is IComponentModel componentModel)
        {
            return componentModel.DefaultExportProvider.GetExportedValue<T>();
        }

        throw new Exception($"Can not find component {nameof(T)}");
    }

    private async Task InitializeLoggerPaneAsync()
    {
        var logPane = await GetServiceAsync<OutputPaneManager>();
        await logPane.InitializeAsync();
    }

    private void SubscribeToGlobalExceptionHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        if (System.Windows.Application.Current != null)
        {
            System.Windows.Application.Current.DispatcherUnhandledException += OnDispatcherUnhandledException;
        }
    }

    private void UnsubscribeFromGlobalExceptionHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;

        if (System.Windows.Application.Current != null)
        {
            System.Windows.Application.Current.DispatcherUnhandledException -= OnDispatcherUnhandledException;
        }
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            if (exception == null || !ExtensionExceptionFilter.IsFromExtension(exception))
            {
                return;
            }

            _logger?.Error("Unhandled exception", exception);
        }
    }

    private void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
    {
        if (ExtensionExceptionFilter.IsFromExtension(e.Exception))
        {
            _logger?.Error("Unobserved task exception", e.Exception);
            e.SetObserved();
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (e.Exception != null && ExtensionExceptionFilter.IsFromExtension(e.Exception))
        {
            _logger?.Error("Unhandled UI exception", e.Exception);
            e.Handled = true;
        }
    }

    private async Task ShowTelemetryNoticeAsync()
    {
        try
        {
            var notice = await VS.GetMefServiceAsync<TelemetryNoticeService>();
            if (notice != null)
            {
                await notice.ShowOnceAsync();
            }
        }
        catch (Exception ex)
        {
            _logger?.Error("Failed to show telemetry notice.", ex);
        }
    }

    private async Task CheckCliFileAsync()
    {
        var cliFileChecker = await GetServiceAsync<ICliFileChecker>();
        if (cliFileChecker != null)
        {
            await cliFileChecker.CheckAsync();
        }
    }

    private async Task StartIdeServerAsync(CancellationToken cancellationToken)
    {
        _ideServerClient = await VS.GetMefServiceAsync<IIdeServerClient>();
        if (_ideServerClient != null)
        {
            await _ideServerClient.StartAsync(cancellationToken);
        }
    }

    private async Task SubscribeOnActiveWindowChangeAsync()
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);

        if (await GetServiceAsync(typeof(SDTE)) is DTE dte)
        {
            var handler = await GetServiceAsync<OnActiveWindowChangeHandler>();
            dte.Events.WindowEvents.WindowActivated += handler.Handle;
        }
    }
}
