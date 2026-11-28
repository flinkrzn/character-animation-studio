# Publishing this prepared snapshot

1. Review README, LICENSE (MIT) and THIRD_PARTY_NOTICES. The MIT grant covers the toolkit source only. Ensure any future contributions or examples have appropriate provenance.
2. Run `pwsh -File Tools/Validate-Package.ps1` and review `Documentation~/Validation.md`.
3. Create an empty public GitHub repository. This local snapshot does not contain a remote URL or credentials.
4. Commit the prepared files using your Git identity, add the actual repository as origin, and push main.
5. After reviewing the public-preview snapshot, create a release tag, e.g. `v0.23.1`, and attach the source archive if desired.
6. Use the actual repository HTTPS clone URL (with `#v0.23.1` for a pinned version) in Unity Package Manager's Git URL installation field. The package is at the repository root; no path suffix is required.

Do not upload the whole game project. No game models, scenes, animation packs, project caches or credentials belong in this repository. Keep the existing package identifier stable for stylesheet and localization loading.
