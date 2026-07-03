# AI Configuration

AI-assisted planning is disabled by default.

## Enable locally

Set the API key in the shell before starting the app:

```powershell
$env:OPENAI_API_KEY = "..."
$env:Roadmap80__AI__Enabled = "true"
.\scripts\start-dev.ps1
```

The API key is read only from the configured environment variable. It should not be stored in `appsettings.json`.

## Settings

Default settings live under `Roadmap80:AI`:

```json
{
  "Roadmap80": {
    "AI": {
      "Enabled": false,
      "Model": "gpt-4.1-mini",
      "ApiKeyEnvironmentVariable": "OPENAI_API_KEY",
      "MinimumConfidenceThreshold": 0.75,
      "RuleBasedMinimumConfidence": 0.75
    }
  }
}
```

PowerShell environment variable overrides:

```powershell
$env:Roadmap80__AI__Enabled = "true"
$env:Roadmap80__AI__Model = "gpt-4.1-mini"
$env:Roadmap80__AI__MinimumConfidenceThreshold = "0.75"
$env:Roadmap80__AI__RuleBasedMinimumConfidence = "0.75"
```

Use Development for smoke tests. Personal capture should run with AI configured if you want chat messages to become proposals.

## Expected behavior

- When AI is enabled and configured, chat-created proposals should be `ai_assisted` or an equivalent reasoning-engine source.
- When AI is disabled, missing an API key, or unavailable, chat messages are saved as raw evidence and no proposal is created.
- Diagnostics should report `fallbackUsed = false`; there is no rule-based semantic fallback.
- Every proposal still requires Confirm.
- Failed deterministic validation prevents commits.
