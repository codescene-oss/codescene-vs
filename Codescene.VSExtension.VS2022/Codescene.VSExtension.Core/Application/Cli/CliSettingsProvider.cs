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
        public string RequiredDevToolVersion => "ae78b78d579a4a19ba4e6f4384a4e00988c5adc2"; // 1.0.108

        public string RequiredCliBinarySha256 => "eee471015a6525849f78c2a97248f1ad4533a84d844a4d0de7aaab4740b4f2f1";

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
