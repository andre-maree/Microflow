# Copilot Instructions

## Project Guidelines
- Skill "s": When the user types "s" (as a command/skill), start the Microflow app by running `func start` in the MicroflowFunctionApp directory as a background terminal, then continuously monitor the host log output for errors while the user separately runs a test. Report any errors found (especially webhook/500 issues) and confirm when the host is up and idle.
- When making a configuration change to a project (e.g., local.settings.json, launchSettings.json, .csproj), always run a Clean on the affected project afterward.