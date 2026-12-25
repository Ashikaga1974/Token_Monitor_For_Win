# Contributing

Thanks for your interest in improving Token Monitor for CC in Win!

## Getting started

1. Install the **.NET 10 SDK** (Windows, WPF).
2. Build and run:
   ```powershell
   dotnet build Token_Monitor_for_CC_in_Win.slnx -c Debug
   dotnet run --project src/TokenMonitorForCcInWin.App
   ```
3. Run the tests:
   ```powershell
   dotnet test Token_Monitor_for_CC_in_Win.slnx
   ```

To see real data you need Claude Code installed and signed in on the same
machine, since the widget reads its OAuth token.

## Pull requests

- Keep changes small and focused.
- Add or update tests for new behavior.
- Keep the `README.md` up to date when features change.
- New UI texts go into both `Resources/Lang/en.json` and `de.json` with the same
  keys and placeholders (a test checks this).
- Make sure `dotnet build` and `dotnet test` pass before opening a PR.

## Coding style

- Code and comments in **English**.
- Prefer small, focused methods.
- Only comment the *why* where it is not obvious.

## Reporting bugs and requesting features

Please use the issue templates under **Issues → New issue**.

Never paste the contents of `%USERPROFILE%\.claude\.credentials.json` or any
access token into an issue.
