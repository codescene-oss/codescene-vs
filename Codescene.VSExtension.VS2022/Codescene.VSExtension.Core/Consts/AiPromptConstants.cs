// Copyright (c) CodeScene. All rights reserved.

namespace Codescene.VSExtension.Core.Consts
{
    public static class AiPromptConstants
    {
        public const string FEATUREFLAG = "ai-prompt";
        public const int MAXINSTRUCTIONSLENGTH = 4000;

        public static readonly string[] RepoInstructionsPath = { ".codescene", "ai-prompt.md" };

        public static class SendToChat
        {
            public const string AUTO = "auto";
            public const string CLIPBOARD = "clipboard";
        }

        public static class TargetKinds
        {
            public const string FILE = "file";
            public const string FUNCTION = "function";
            public const string GOAL = "goal";
        }

        public static class CopyReasons
        {
            public const string REQUESTED = "requested";
            public const string NOCHAT = "no-chat";
            public const string SETTING = "setting";
        }
    }
}
