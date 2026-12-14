// Copyright (c) CodeScene. All rights reserved.

using System.ComponentModel.Composition;
using System.IO;
using System.Reflection;
using Codescene.VSExtension.Core.Interfaces.Cli;

namespace Codescene.VSExtension.Core.Application.Cli
{
    [Export(typeof(ICliSettingsProvider))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public class CliSettingsProvider : ICliSettingsProvider
    {
        // single point of truth for CLI version
        // used by the build pipeline to bundle the CLI with the extension
        public string RequiredDevToolVersion => "1fd9bc93efe790179072cc422ba0bbded59f62a4"; // 1.0.109

        public string RequiredCliBinarySha256 => "a3366f0ce043d3cdafaf741f594cc799fa534cfaa17d707f67c36ab941d9726e";

        public string CliArtifactName => $"cs-ide-windows-amd64-{RequiredDevToolVersion}.zip";

        public string CliArtifactUrl => $"{ArtifactBaseUrl}{CliArtifactName}";

        public string CliFileName => "cs-ide.exe";

        public string ArtifactBaseUrl => "https://downloads.codescene.io/enterprise/cli/";

        public string CliFileFullPath => Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), CliFileName);

        public string RequiredAgentVersion => "1.2.1";

        public string RequiredAgentBinarySha256 => "d385378c89aa6e5798d03bb4b6a519a9fdeaa264ec9ddfdf082cfa44c7e58a93";

        public string AgentFileName => "cs-agent.exe";

        public string AgentFileFullPath => Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), AgentFileName);
    }
}
