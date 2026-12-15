// Copyright (c) CodeScene. All rights reserved.

namespace Codescene.VSExtension.Core.Consts
{
    public static class ObjectivesConstants
    {
        public const string FIXGOALSOURCE = "objectives";

        public static class Capabilities
        {
            public const string OBJECTIVES = "objectives-v1";
            public const string GOALWORKSESSIONS = "goal-work-sessions-v1";
        }

        public static class FeatureFlags
        {
            public const string OBJECTIVES = "ide-objectives";
            public const string GOALFIX = "ide-goal-fix";
            public const string GOALWORKSESSIONS = "goal-work-sessions";
        }

        public static class MessageTypes
        {
            public const string GOALWORKSESSIONSTART = "goal-work-session-start";
            public const string FIXGOAL = "fix-goal";
        }

        public static class StartResults
        {
            public const string STARTED = "started";
            public const string UNAVAILABLE = "unavailable";
            public const string GOALINACTIVE = "goal-inactive";
            public const string PARENTINACTIVE = "parent-inactive";
            public const string NETWORK = "network";
            public const string SCOPEMISSING = "scope-missing";
            public const string SIGNEDOUT = "signed-out";
        }

        public static class Outcomes
        {
            public const string REACHED = "reached";
            public const string IMPROVED = "improved";
            public const string UNABLE = "unable";
        }
    }
}
