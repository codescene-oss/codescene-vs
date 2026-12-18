# CodeScene - Code Analysis and Refactoring
[![CodeScene Average Code Health](https://codescene.io/projects/66574/status-badges/average-code-health)](https://codescene.io/projects/66574)

## What is CodeScene for Visual Studio? ##
[CodeScene](http://www.codescene.com) is the only code analysis tool with a **proven business impact**. It serves as a **safeguard** against introducing code changes that could negatively affect your business outcomes.

CodeScene promotes **healthy, maintainable code** by providing clear, actionable insights and guidance on how to improve your codebase.

By using CodeScene, developers can spend less time deciphering and refactoring code, and more time focusing on what truly matters: **solving problems and delivering value**.

## The CodeScene CodeHealth™ metric ##
CodeScene’s [CodeHealth™](https://codescene.io/docs/guides/technical/code-health.html) metric is the software industry’s only code-level metric with proven business impact, measured through fact-based, winning research. It’s a metric that you can trust. The extension analyses and scores your code as you type, and adds diagnostic items that highlights any [code smells](#code-smells).
CodeScene supports [most popular languages](https://codescene.io/docs/usage/language-support.html#supported-programming-languages).

## Safeguarding your code changes ##
Instant feedback is vital for maintaining high-quality code during development. By analyzing code as it’s written, developers may identify issues immediately. This interactive feedback loop encourages better coding habits, speeds up learning, and reduces the need for extensive rework later. 

Continuous feedback fosters a sense of flow and confidence, as you instantly can see the impact of your changes on overall code health. In short, interactive monitoring turns code quality from a delayed review process into a **continuous, integrated part of writing code**, ensuring long-term maintainability and faster, safer development.

The **Code Health Monitor** flags for drops in code health in real time and offers instant recommendations to keep your code maintainable.

<img style="margin: 10px 10px 10px 10px;" src="screenshots/monitor.gif" width="500">

> **_NOTE:_** _The Code Health Monitor is currently available to all users for a limited time period. However, this capability will become accessible only to CodeScene customers in future_.

## Overview of Available Features ##
| Feature | Description | What it looks like |
|---------|-------------|--------------------|
| **Code Health Monitor*** | The Code Health Monitor continuously tracks changes in your code, highlighting any improvements or degradations you introduce. Each file displays both its previous and current Code Health score, along with a clear delta value showing the overall change. You can easily see the impact of your modifications at the file or function level, including the status of any associated Code Smells—whether you’ve introduced new ones or resolved existing issues. With this level of visibility, there’s no longer any excuse for allowing Code Health to decline in your codebase. | <img style="margin: 10px 10px 10px 10px;" src="screenshots/monitor.png" alt="Monitor" width="2000px"/> |
| **Inline Code Smell detection** | Code smells often lead to issues such as increased technical debt, more bugs, and reduced overall quality of the software. You can find detailed information for each code smell by either clicking the corresponding inline action notation in the editor, by examining the diagnostics (squigglies or in the Problems view), or by using the Quick Fix action menu (light bulb).| <img style="margin: 10px 10px 10px 10px;" src="screenshots/codesmells.png" alt="Code Smells" width="2000px"/> |
| **Refactoring Guidance** | Our mission is to educate and raise awareness about Code Health and its impact on your efficiency as a developer. The CodeScene extension equips you with rich insights into Code Smells and provides clear, actionable guidance on how to address issues that may exist in your codebase. We include relevant examples that illustrate the essence of Code Smells, along with common patterns and practical solutions to help you write cleaner, more maintainable code. | <img style="margin: 10px 10px 10px 10px;" src="screenshots/documentation.png" alt="Code Smell Documentation" width="2000px"/> |
| **Fix with your AI assistant** | Hand a code smell or a Goal to your own AI assistant. **Send to chat** opens your IDE's AI chat with a prompt that names the file, the function, the code smells and CodeScene's guidance for them. **Copy prompt to clipboard** copies the same prompt for any other assistant. See [Fixing issues with your AI assistant](#fixing-issues-with-your-ai-assistant). | <img style="margin: 10px 10px 10px 10px;" src="screenshots/ai-prompt.png" alt="Send to chat" width="2000px"/> |
| **Error List View** | When a file is opened in the editor, it is instantly scanned for existing Code Health issues. All discovered issues are then listed as warnings in the IDE Error List View. This way you instantly get an overview of all opportunities a file has for improvements. | <img style="margin: 10px 10px 10px 10px;" src="screenshots/problems.png" alt="Problem View" width="2000px"/> |
| **Custom Code Health rules** | To customize the code analysis you can either use local [Code Comment Directives](https://codescene.io/docs/guides/technical/code-health.html#disable-local-smells-via-code-comment-directives) or create a `code-health-rules.json` file which applies to the entire project. | <img style="margin: 10px 10px 10px 10px;" src="screenshots/custom_directive.png" alt="ACR" width="2000px"/> |

_* Available time-limited for non CodeScene customers._

## Configuration ##

You can add configuration files to the git repository to customize and control behavior in the Extension. They should be located in a `.codescene` folder, at the repository root. In addition, we also have a Settings page for personalized configuration of the extension.

### code-health-rules.json ###

Location: `.codescene/code-health-rules.json`

You can find more documentation on its content [here](https://codescene.io/docs/guides/technical/code-health.html#customize-the-code-health-rules-via-json)

### config.json ###

Location: `.codescene/config.json`

The bundled CLI (since 0.9.0) picks the Git merge base used for delta analysis. See [Baseline resolution](docs/baseline-resolution.md) for the full algorithm, examples, and troubleshooting.

Example configuration:
```json
{
  "baseline_branch": "develop"
}
```
| Property | Type | Default | Description |
|----------|------|---------|-------------|
| **baseline_branch** | String | Automatic (see [Baseline resolution](docs/baseline-resolution.md)) | Branch name used to resolve the merge base with `HEAD` (remote `origin/<branch>` preferred over local). Replaces the default ref list entirely when set.

### Settings ###

Location: `Code Health Monitor` > `Extension Settings`

| Property | Type | Default | Description |
|----------|------|---------|-------------|
| **Auth Token** | String | - | Personal access token — an alternative to signing in. The token is encrypted with Windows DPAPI for the current user before being stored in Visual Studio settings. |
| **Show Debug Logs** | Boolean | false | Enable/Disable debug logging in the CodeScene log file, and Output window. |
| **AI Prompt: Enabled** | Boolean | true | Show the **Send to chat** and **Copy prompt to clipboard** buttons. They need you to be signed in to CodeScene. |
| **AI Prompt: Personal Instructions** | String | - | Your own instructions, added to every prompt from **Send to chat** and **Copy prompt to clipboard**. See [Fixing issues with your AI assistant](#fixing-issues-with-your-ai-assistant). |
| **AI Prompt: Send To Chat** | `auto`, `clipboard` | `auto` | Where **Send to chat** sends the prompt: `auto` opens GitHub Copilot Chat when it is available, `clipboard` always copies the prompt. |

### Fixing issues with your AI assistant ###

When you are signed in to CodeScene, or have set an **Auth Token**, two buttons appear next to code smells in the Code Health Monitor, in the code smell documentation and on Goals:

- **Send to chat** opens GitHub Copilot Chat with a prompt that names the file, the function, the code smells and CodeScene's guidance for them. The prompt is typed into the chat's input but not sent, so you can edit it first. If the input already has text in it, or the prompt can't be typed in, paste it from the clipboard instead. If no AI chat is available, the prompt is only copied.
- **Copy prompt to clipboard** only copies the prompt, for use with any other AI assistant.

**Send to chat** works with these AI chats in Visual Studio:

| AI chat | Where to get it | Where the prompt goes |
|---------|-----------------|-----------------------|
| **GitHub Copilot Chat** | Included in Visual Studio 2022 17.10 and later, and in Visual Studio 2026 | The **GitHub Copilot Chat** window opens with the prompt in its input. With the new Copilot chat experience, a new session is started first if the chat shows its list of sessions. |

If you use an AI assistant with its own chat, such as Claude Code, set **AI Prompt: Send To Chat** to `clipboard`.

To add your own instructions to every prompt, use **AI Prompt: Personal Instructions**. For instructions everyone working in a repository should share, commit them to `.codescene/ai-prompt.md`; they are added before your personal instructions. Each is limited to 4000 characters, and neither replaces CodeScene's own instructions.

If the [CodeScene CodeHealth MCP server](https://github.com/codescene-oss/codescene-mcp-server) is installed, the prompt asks your AI assistant to use it to check the result.

### Telemetry ###

We collect anonymized telemetry for tracking usage and feature engagement. CodeScene adheres to Visual Studio's privacy settings to enable/disable this.

## Release notes ##

See the [GitHub Releases](https://github.com/codescene-oss/codescene-vs/releases) page for release notes and version history.
