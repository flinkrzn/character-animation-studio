# Publishing updates and releases

1. Review README, LICENSE (MIT) and THIRD_PARTY_NOTICES. The MIT grant covers the toolkit source only. Ensure any future contributions or examples have appropriate provenance.
2. Run `pwsh -File Tools/Validate-Package.ps1` and review `Documentation~/Validation.md`.
3. Use the existing public repository: `https://github.com/flinkrzn/character-animation-studio`. Review the changed files before publishing; do not commit credentials.
4. Commit using your Git identity and push to the intended branch. Check the GitHub Actions result after the push.
5. For a release, review the snapshot, create a tag such as `v0.23.1`, and publish matching release notes. Attach a source archive if desired. Creating a branch update does not automatically create a release tag.
6. Use `https://github.com/flinkrzn/character-animation-studio.git` in Unity Package Manager's Git URL field. A suffix such as `#v0.23.1` pins a version only after that tag has been published. The package is at the repository root; no path suffix is required.

Do not upload the whole game project. No game models, scenes, animation packs, project caches or credentials belong in this repository. Keep the existing package identifier stable for stylesheet and localization loading.
