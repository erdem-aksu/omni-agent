# Contributing to OmniAgent

Thanks for helping. This page covers the development setup, the commands CI runs and the conventions a pull request should follow. See the [README](README.md) for what the project does and how to run it.

## Development environment

Prerequisites (the same as the README's Windows quick start):

- [.NET 11 SDK](https://dotnet.microsoft.com/download) (`global.json` pins `11.0.100` and allows newer feature bands)
- Docker, for PostgreSQL and Redis
- Node.js LTS and Yarn classic, for the web app's styles and scripts
- The trusted .NET development certificate: `dotnet dev-certs https --trust`

On Windows, `scripts/install-local.ps1` checks the prerequisites, creates local configuration and secrets, starts PostgreSQL and Redis, and runs the internal API and the web app. `scripts/start-local.ps1` starts them again later. The README explains the options.

To run the parts yourself:

```bash
dotnet run --project src/OmniAgent.HttpApi.Internal.Host   # internal API
dotnet run --project src/OmniAgent.Blazor                  # web app
dotnet run --project src/OmniAgent.Agent                   # worker
```

The web app's front-end assets are built from `src/OmniAgent.Blazor` with `yarn build`, or `yarn watch` while developing.

Secrets stay in gitignored `appsettings.secrets.json` files or environment variables. Never commit them.

## Build and test

```bash
dotnet build OmniAgent.slnx
dotnet test OmniAgent.slnx
```

CI (`.github/workflows/ci.yml`) runs these three test projects on every pull request:

```bash
dotnet test test/OmniAgent.Domain.Tests/OmniAgent.Domain.Tests.csproj
dotnet test test/OmniAgent.Application.Tests/OmniAgent.Application.Tests.csproj
dotnet test test/OmniAgent.EntityFrameworkCore.Tests/OmniAgent.EntityFrameworkCore.Tests.csproj
```

Add or update tests with every behavior change. Tests that need the database use the EF Core test project; plugin and pure logic tests live in the Application or Domain test projects.

## Code style

[`AGENTS.md`](AGENTS.md) is the source of truth and also applies to human contributors. The main points:

- C# 12 or newer syntax: file-scoped namespaces, collection expressions (`[]`), `= new()`, `required` properties, `field` keyword.
- Expression-bodied members for one-liners, pattern matching instead of `as` plus null check, `nameof` instead of member-name strings, string interpolation, `foreach` over `for`.
- `var` when the type is obvious from the right-hand side.
- `async` and `await` throughout. No `.Result` or `.Wait()`.
- No comments that repeat what the code does. Use `// ignore` in a catch block that swallows an exception on purpose.
- Match the neighboring files in the same module before introducing a new pattern.
- UTF-8 without BOM, CRLF line endings, no trailing newline at the end of `.cs` files. `.editorconfig` settings are included in `AGENTS.md`.
- Remove unused `using` directives and sort the rest with `System` first, then alphabetically.

Dates are stored and transferred in UTC.

## Database changes

Entity changes need an EF Core migration in `src/OmniAgent.EntityFrameworkCore/Migrations`. Create it in the same pull request as the entity change. Migrations and seed data are applied on startup.

## Localization

User-facing text goes into the localization files under `src/OmniAgent.Domain.Shared/Localization/OmniAgent/` (`en.json` and `tr.json`). Add every key to both languages.

## Plugins

See [docs/plugin-development.md](docs/plugin-development.md).

## Pull requests

1. Open an issue first for larger changes so the direction can be agreed.
2. Branch from `main` and keep the pull request focused on one change.
3. Make sure the build and the three test projects above pass.
4. Describe what changed and why, and how you tested it. Mention migrations and new settings.
5. For security issues, follow [SECURITY.md](SECURITY.md) instead of opening a public pull request.

By contributing you agree that your contribution is licensed under the project's [MIT license](LICENSE).
