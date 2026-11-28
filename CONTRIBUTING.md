# Contributing

Use Unity 6000.6.9f1 and install this repository as a local UPM package into an otherwise clean project. Keep Runtime independent of UnityEditor; editor tools belong in Editor. Preserve existing .meta GUIDs. Never commit Library, Temp, generated characters, third-party content or credentials.

Run `pwsh -File Tools/Validate-Package.ps1`, compile both package assemblies in Unity, and exercise the changed workflow using a minimal character you may redistribute. A successful compile does not validate animation quality or skin weights. Explain the change, validation and limitations in your pull request.

Avoid drive-letter paths and dependencies on the development game's scenes. External asset integrations must remain optional and handle missing assets clearly.
