// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text.Editor;

namespace Codescene.VSExtension.VS2022.Application.AiPrompt
{
    internal static class ChatPromptBoxFinder
    {
        public const string PromptContainerName = "ChatPrompt";
        private const string StructuredRole = "STRUCTURED";
        private const string HarnessPromptRole = "HarnessPromptEditorViewBox";
        private const string SessionListType = "HarnessChatHistoryPanel";

        private static readonly string[] ChatRoles = { "ChatTextViewRole", "copilot-ChatTextViewRole" };

        public static IWpfTextView Find()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var candidates = AllTextViews().Where(IsUsablePromptBox).ToList();
            return candidates.FirstOrDefault(view => view.HasAggregateFocus) ?? candidates.LastOrDefault();
        }

        public static string Describe()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var elements = AllElements().ToList();
            var textViews = elements.OfType<IWpfTextView>().Select(DescribeTextView);
            var chatTypes = elements
                .Select(element => element.GetType().Name)
                .Where(IsChatLike)
                .Distinct();
            return $"sources: {PresentationSource.CurrentSources.OfType<PresentationSource>().Count()}, elements: {elements.Count}, "
                + $"text views: [{string.Join("; ", textViews)}], "
                + $"chat types: [{string.Join(", ", chatTypes)}]";
        }

        public static bool SessionListVisible()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            return AllElements()
                .OfType<FrameworkElement>()
                .Any(element => element.IsVisible && element.GetType().Name == SessionListType);
        }

        private static bool IsUsablePromptBox(IWpfTextView view)
        {
            return !view.IsClosed
                && view.VisualElement.IsVisible
                && !view.Options.GetOptionValue(DefaultTextViewOptions.ViewProhibitUserInputId)
                && (view.Roles.Contains(HarnessPromptRole) || IsClassicPromptBox(view));
        }

        private static bool IsClassicPromptBox(IWpfTextView view)
        {
            return view.Roles.ContainsAny(ChatRoles)
                && (!view.Roles.Contains(StructuredRole) || IsInsidePromptContainer(view.VisualElement));
        }

        private static bool IsInsidePromptContainer(DependencyObject element)
        {
            for (var current = element; current != null; current = VisualTreeHelper.GetParent(current))
            {
                if (current is FrameworkElement framework && framework.Name == PromptContainerName)
                {
                    return true;
                }
            }

            return false;
        }

        private static string DescribeTextView(IWpfTextView view)
        {
            var readOnly = view.Options.GetOptionValue(DefaultTextViewOptions.ViewProhibitUserInputId);
            return $"{string.Join(",", view.Roles)} visible={view.VisualElement.IsVisible} readOnly={readOnly} "
                + $"inChatPrompt={IsInsidePromptContainer(view.VisualElement)} closed={view.IsClosed}";
        }

        private static bool IsChatLike(string name)
        {
            return name.IndexOf("chat", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("copilot", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static IEnumerable<IWpfTextView> AllTextViews()
        {
            return AllElements().OfType<IWpfTextView>();
        }

        private static IEnumerable<DependencyObject> AllElements()
        {
            var roots = PresentationSource.CurrentSources
                .OfType<PresentationSource>()
                .Select(source => source.RootVisual)
                .Where(root => root != null)
                .ToList();
            return roots.SelectMany(ElementsUnder);
        }

        private static IEnumerable<DependencyObject> ElementsUnder(DependencyObject root)
        {
            var pending = new Stack<DependencyObject>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                var current = pending.Pop();
                yield return current;
                if (current is IWpfTextView)
                {
                    continue;
                }

                for (var i = 0; i < VisualTreeHelper.GetChildrenCount(current); i++)
                {
                    pending.Push(VisualTreeHelper.GetChild(current, i));
                }
            }
        }
    }
}
