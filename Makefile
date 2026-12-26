# Claims Assist: one entry point for developers and CI. `make help` lists the targets.
# CI passes MISE= because its setup actions already put dotnet/node/pnpm on PATH.
.DEFAULT_GOAL := help
MISE ?= mise exec --
DOTNET := $(MISE) dotnet
PNPM := $(MISE) pnpm
SLN := ClaimsAssist.slnx
export DOTNET_NOLOGO := 1
export DOTNET_CLI_TELEMETRY_OPTOUT := 1
export NG_CLI_ANALYTICS := false

.PHONY: help setup up down reset-data dev test test-dotnet test-web test-int lint lint-dotnet lint-web fmt build doctor psql mongo-shell migration samples test-local-llm

help: ## List targets
	@grep -E '^[a-z-]+:.*## ' $(MAKEFILE_LIST) | awk -F':.*## ' '{printf "  %-14s %s\n", $$1, $$2}'

setup: ## Install toolchains (mise), restore .NET packages, install web dependencies
	mise install
	$(DOTNET) restore $(SLN)
	$(DOTNET) tool restore
	$(PNPM) -C web install --frozen-lockfile

.env:
	cp .env.example .env

up: .env ## Start Postgres 18 + MongoDB 8 in Docker (127.0.0.1:17432 / :17017)
	docker compose up -d --wait postgres mongo

down: ## Stop the containers (data volumes are kept)
	docker compose down

reset-data: ## Remove containers AND data volumes (CONFIRM=1 required)
	@test "$(CONFIRM)" = 1 || { echo "This deletes the local databases. Run: make reset-data CONFIRM=1"; exit 1; }
	docker compose down -v

dev: .env ## Run the API (dotnet watch, :17001) and Angular (ng serve, :17000); Ctrl-C stops both
	scripts/dev.sh

build: ## Build the .NET solution and the Angular app
	$(DOTNET) build $(SLN)
	$(PNPM) -C web build

test: test-dotnet test-web ## Fast tests: .NET unit/architecture/API + Angular (no Docker)

test-dotnet: ## .NET unit, architecture and API tests (no Docker)
	$(DOTNET) test --project tests/ClaimsAssist.UnitTests

test-web: ## Angular unit tests (Vitest)
	$(PNPM) -C web ng test --watch=false

test-int: ## Integration tests (Testcontainers: Postgres 18 + Mongo 8; needs Docker)
	$(DOTNET) test --project tests/ClaimsAssist.IntegrationTests

MODEL ?= qwen3:8b
test-local-llm: ## Opt-in: the real local model on every sample (Ollama; MODEL=qwen3:8b to switch)
	@rm -f tests/ClaimsAssist.IntegrationTests/bin/Debug/net10.0/local-llm-report.txt
	RUN_LOCAL_LLM=1 LOCAL_LLM_MODEL=$(MODEL) $(DOTNET) test --project tests/ClaimsAssist.IntegrationTests -- \
		--filter-namespace ClaimsAssist.IntegrationTests.LocalLlm; status=$$?; \
		cat tests/ClaimsAssist.IntegrationTests/bin/Debug/net10.0/local-llm-report.txt 2>/dev/null; exit $$status

lint: lint-dotnet lint-web ## Formatting + analyzers (.NET), ESLint (Angular)

lint-dotnet:
	$(DOTNET) format $(SLN) --verify-no-changes
	$(DOTNET) build $(SLN) -warnaserror

lint-web:
	$(PNPM) -C web ng lint

fmt: ## Apply .NET formatting and ESLint fixes
	$(DOTNET) format $(SLN)
	$(PNPM) -C web ng lint --fix

doctor: ## Tool versions, images, Ollama, inotify limit, ports 17000-17099
	scripts/doctor.sh

psql: ## psql into the local Postgres
	docker compose exec postgres psql -U claims_assist -d claims_assist

mongo-shell: ## mongosh into the local Mongo
	docker compose exec mongo mongosh claims_assist

migration: ## Add an EF Core migration: make migration NAME=AddSomething
	@test -n "$(NAME)" || { echo "usage: make migration NAME=<PascalCaseName>"; exit 1; }
	$(MISE) dotnet ef migrations add $(NAME) -p src/ClaimsAssist.Infrastructure -s src/ClaimsAssist.Api -o Persistence/Migrations

samples: ## Regenerate the synthetic sample claims in samples/ (stdlib Python)
	python3 scripts/make-samples.py
