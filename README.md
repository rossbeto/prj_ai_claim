# Claims Assist

An AI-first insurance claims demo. A customer reports a loss; a **local LLM (Ollama)** turns the story and
documents into a structured claim with evidence quotes; **deterministic rules** route it to *fast track* or
*needs review*; an **adjuster** reviews and decides in an Angular UI.

Stack: .NET 10 (ASP.NET Core Minimal APIs, EF Core) · Angular 22 · PostgreSQL 18 · MongoDB 8 · Ollama ·
xUnit v3 · Testcontainers · Vitest · Playwright · Docker

## Quick start
```bash
make setup     # mise toolchains (dotnet 10, node 24, pnpm 12), restore, pnpm install
make up        # Postgres + Mongo in Docker
make dev       # API http://localhost:17001/healthz  +  UI http://localhost:17000
make test      # fast tests (no Docker)
make test-int  # integration tests (Testcontainers)
```
