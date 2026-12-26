# Software factory

The Qwiq factory is a checked-in path from "this code needs a change" to a reviewed pull request. It combines two agent plugins with the build and test gates that this repository already has.

| Plugin                         | Source                                                                                              | Hosts                    | Role                                                         |
| ------------------------------ | --------------------------------------------------------------------------------------------------- | ------------------------ | ------------------------------------------------------------ |
| `github-copilot-modernization` | [microsoft/github-copilot-modernization](https://github.com/microsoft/github-copilot-modernization) | Copilot CLI              | Finds framework, dependency, and CVE work                    |
| `project-toolkit`              | [rjmurillo/ai-agents](https://github.com/rjmurillo/ai-agents)                                       | Copilot CLI, Claude Code | Specifies, plans, builds, tests, reviews, and ships the work |

Claude Code cannot load the Microsoft plugin, because that repository publishes no Claude Code marketplace file.

## Install

The repository settings declare the plugins, so every clone uses the same set.

**GitHub Copilot CLI** installs both plugins by itself:

1. Run `copilot` in the repository root.
2. Trust the folder when the CLI asks.
3. Run `copilot plugin list` to see both plugins.

Start it interactively the first time. A short `copilot -p` run can exit before the install finishes.

**Claude Code** registers the marketplace when you trust the folder, but it needs one install command in each clone:

```bash
claude plugin install project-toolkit@ai-agents --scope project
```

Skip that command if you already enabled the plugin in your user settings.

| File                            | Read by                     |
| ------------------------------- | --------------------------- |
| `.github/copilot/settings.json` | Copilot CLI                 |
| `.claude/settings.json`         | Claude Code and Copilot CLI |

Do not copy agent or skill files into this repository. The plugins supply them, and `.gitignore` excludes the copies.

> [!IMPORTANT]
> When you trust the folder, the Microsoft plugin can run its tool hooks and start its MCP server through `npx`. Both plugins follow the default branch of their source repository. To opt out on your machine, set the plugin to `false` in `.github/copilot/settings.local.json` or `.claude/settings.local.json`.

## Stations

| Station    | Run                                             | Output                                         |
| ---------- | ----------------------------------------------- | ---------------------------------------------- |
| 1. Check   | `pwsh scripts/Invoke-Factory.ps1`               | Valid plugin settings and target frameworks    |
| 2. Assess  | `pwsh scripts/Invoke-Factory.ps1 -Stage Assess` | Report in `.github/modernize/` (not committed) |
| 3. Specify | `/project-toolkit:spec` with one finding        | Acceptance criteria                            |
| 4. Plan    | `/project-toolkit:plan`                         | Ordered tasks                                  |
| 5. Build   | `/project-toolkit:build`                        | Tested commits                                 |
| 6. Gate    | `pwsh scripts/Invoke-Factory.ps1 -Stage Gate`   | Solution build and net10.0 unit tests          |
| 7. Review  | `/project-toolkit:review`                       | Findings to fix                                |
| 8. Ship    | `/project-toolkit:ship`                         | Pull request to `develop`                      |

The slash commands are the Claude Code names. In Copilot CLI, name the skill in the prompt, for example `Use /plan for this finding`.

Assess took 10 to 16 minutes and about 1 Copilot credit per run in December 2026. It needs a clean working tree, and it fails if the agent moves `HEAD`, changes a file that git tracks or does not ignore, or produces no verified report. The agent runs tools without a prompt and with your permissions, and the denied `git commit` and `git push` commands are not a sandbox. Run Assess only on code that you trust, or in a container. The plugin installs .NET AppCAT in `~/.appcat-dotnet` on the first run.

Run Assess through the script. It works around two defects that stop plugin 1.24.0 in Copilot CLI on Linux:

- The agent's hooks need `APPMOD_HOOK_SCRIPTS_DIR`, which Copilot CLI does not set.
- AppCAT writes an absolute report path under the current directory, so the plugin cannot find the report.

Check also runs in CI.

## Rules for every change

- Every project in `src` targets `net10.0`.
- `Qwiq.Client.Soap` and `Qwiq.Identity.Soap` target `net472` and `net10.0`. The TFS SOAP client has no modern .NET build, so their `net10.0` builds use the REST client. Keep the public API of the two builds the same.
- Keep `net472`, `net48`, and `net481` on the other packages. Consumers on .NET Framework use them.
- Keep the public API compatible.
- A person reviews the pull request. The factory does not merge.
