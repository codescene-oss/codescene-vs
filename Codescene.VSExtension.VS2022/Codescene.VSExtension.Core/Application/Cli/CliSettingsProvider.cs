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
        public string RequiredDevToolVersion => "f1828eb244ce0dbd16198cb8c1fbae06bcf54f3e"; // 1.0.107

        public string RequiredCliBinarySha256 => "9fc02321c3588d98e3a0f176cc38ee884d60caa319e70f1f1aabe3958f05c3f8";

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
