// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Codescene.VSExtension.Core.Interfaces;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell;

namespace Codescene.VSExtension.VS2022.ToolWindows.WebComponent;

internal static class SafeToolWindowContent
{
    public static async Task<FrameworkElement> CreateAsync(string title, Func<Task<FrameworkElement>> create)
    {
        ILogger logger = null;

        try
        {
            logger = await VS.GetMefServiceAsync<ILogger>();
            logger.Info($"Creating tool window content for '{title}'.");

            var content = await create();
            if (content != null)
            {
                return content;
            }

            logger.Warn($"Tool window '{title}' produced no content.");
        }
        catch (Exception ex)
        {
            logger?.Error($"Could not create tool window '{title}'", ex);
        }

        return await CreateFallbackAsync(title);
    }

    private static async Task<FrameworkElement> CreateFallbackAsync(string title)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

        var text = new TextBlock
        {
            Text = $"{title} could not be loaded. Details are in the CodeScene output pane and in the log file under %LOCALAPPDATA%\\Codescene.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8),
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.ToolWindowTextBrushKey);

        return text;
    }
}
