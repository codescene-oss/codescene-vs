// Copyright (c) CodeScene. All rights reserved.

using System.Linq;
using System.Threading.Tasks;
using Codescene.VSExtension.Core.Interfaces.Objectives;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Imaging.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Codescene.VSExtension.VS2022.Application.Objectives
{
    internal sealed class InfoBarNotice : IVsInfoBarUIEvents
    {
        private readonly TaskCompletionSource<string> _choice = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        private uint _cookie;

        private InfoBarNotice()
        {
        }

        public static async Task<string> ShowAsync(ObjectivesNoticeLevel level, string message, string[] actions)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var factory = Package.GetGlobalService(typeof(SVsInfoBarUIFactory)) as IVsInfoBarUIFactory;
            if (factory == null || !TryGetMainInfoBarHost(out var host))
            {
                return null;
            }

            var model = new InfoBarModel(
                new[] { new InfoBarTextSpan(message) },
                (actions ?? new string[0]).Select(action => new InfoBarButton(action)).ToArray(),
                Moniker(level),
                isCloseButtonVisible: true);
            var element = factory.CreateInfoBar(model);
            if (element == null)
            {
                return null;
            }

            var notice = new InfoBarNotice();
            element.Advise(notice, out notice._cookie);
            host.AddInfoBar(element);
#pragma warning disable VSTHRD003
            return await notice._choice.Task;
#pragma warning restore VSTHRD003
        }

        public void OnClosed(IVsInfoBarUIElement infoBarUIElement)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            infoBarUIElement.Unadvise(_cookie);
            _choice.TrySetResult(null);
        }

        public void OnActionItemClicked(IVsInfoBarUIElement infoBarUIElement, IVsInfoBarActionItem actionItem)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _choice.TrySetResult(actionItem.Text);
            infoBarUIElement.Close();
        }

        private static ImageMoniker Moniker(ObjectivesNoticeLevel level)
        {
            switch (level)
            {
                case ObjectivesNoticeLevel.Error:
                    return KnownMonikers.StatusError;
                case ObjectivesNoticeLevel.Warning:
                    return KnownMonikers.StatusWarning;
                default:
                    return KnownMonikers.StatusInformation;
            }
        }

        private static bool TryGetMainInfoBarHost(out IVsInfoBarHost host)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            host = null;
            if (Package.GetGlobalService(typeof(SVsShell)) is not IVsShell vsShell)
            {
                return false;
            }

            if (vsShell.GetProperty((int)__VSSPROPID7.VSSPROPID_MainWindowInfoBarHost, out var obj) != VSConstants.S_OK)
            {
                return false;
            }

            host = obj as IVsInfoBarHost;
            return host != null;
        }
    }
}
