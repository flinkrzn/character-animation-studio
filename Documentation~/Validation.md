# Release validation — 0.23.1

Validated locally on Windows with Unity 6000.6.9f1 in a newly created project, without the development game's Assets or manifest.

Passed:

- Unity Package Manager resolved the local package and declared dependencies.
- Runtime and Editor assemblies compiled successfully (Unity batch process exit 0).
- UPM stylesheet lookup and seven external translation tables resolved.
- Generated Humanoid template produced a valid human Avatar.
- Procedural walk generation produced animation curves.
- Animator Controller export succeeded.
- Source-only boundary checks and duplicate GUID checks passed.

To repeat the smoke check: create a clean Unity 6000.6.9f1 project, install this repository from disk, copy `Tests~/PublicPackageSmoke.cs` into that project's `Assets/Editor`, then run Unity in batch mode with `-projectPath <test-project> -executeMethod PublicPackageSmoke.Run -quit -logFile <log-file>`. Expect `PUBLIC_PACKAGE_SMOKE_PASS` and process exit 0. The test generates only data in the disposable test project. Remove the copied test script after testing.

The GitHub workflow runs source checks only; it does not claim to run licensed Unity compilation. Full manual regression of all rigging, physics, weight-paint and live-editing workflows has not been performed for this snapshot. Other Unity versions, operating systems and build targets are not validated. This is a public preview.

## Documentation review

The English documentation was reviewed for spelling, grammar, terminology and consistency with the public-preview scope. A local English dictionary check was used, with technical terms and product names reviewed separately. Relative document and image links, renamed files and all 132 roadmap proposal identifiers were checked before publication. This documentation review does not expand the runtime validation described above.
