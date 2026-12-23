// Copyright (c) CodeScene. All rights reserved.

using System.Threading.Tasks;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces.Telemetry;
using Codescene.VSExtension.Options;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Shell;

namespace Codescene.VSExtension.Commands;

[Command(PackageGuids.CodeSceneCmdSetString, PackageIds.OpenSettings)]
internal sealed class OpenSettingsCommand : BaseCommand<OpenSettingsCommand>
{
    protected override async Task ExecuteAsync(OleMenuCmdEventArgs e)
    {
        SendTelemetry();

        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
        await VS.Settings.OpenAsync<OptionsProvider.GeneralOptions>();
    }

    private void SendTelemetry()
    {
        var package = CodeScenePackage.Instance;
        if (package == null)
        {
            return;
        }

        package.JoinableTaskFactory.RunAsync(async () =>
        {
            var telemetryManager = await VS.GetMefServiceAsync<ITelemetryManager>();
            await telemetryManager.SendTelemetryAsync(Constants.Telemetry.OPENSETTINGS, cancellationToken: package.PackageDisposalToken);
        }).FileAndForget("OpenSettingsCommand/Execute");
    }
}
