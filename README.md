# EveryPOV

> One event. Many people. Countless perspectives. One place to bring them together.

Collaborative event photo collection platform — responsive web / PWA MVP built as a modular monolith.

## Architecture Summary

- **`apps/web`** — Next.js (App Router) + TypeScript + Tailwind CSS (marketing site, auth, organiser dashboard, QR guest join/upload/gallery, admin).
- **`apps/api`** — ASP.NET Core Web API (.NET 10) with modular boundaries, ASP.NET Core Identity (HttpOnly `SameSite` cookies + CSRF), OpenAPI, PostgreSQL via EF Core.
- **`apps/worker`** — .NET 10 Worker Service for background photo validation, WebP thumbnail generation (SkiaSharp), and event deletion cleanup.
- **Original photo storage** — Organiser's connected **Google Drive** (`drive.file` OAuth 2.0 scope). Required before an event accepts guest uploads. Guests upload directly to Drive via server-initiated resumable upload URIs (organiser OAuth tokens never leave the backend).
- **Thumbnail storage** — S3-compatible store (Cloudflare R2 in production, MinIO locally) storing lightweight, GPS/EXIF-stripped WebP thumbnails for fast gallery loading.

## Local Setup

### Prerequisites
- Node.js 20+ and npm
- .NET 10 SDK
- Docker Desktop (for local PostgreSQL, MinIO, and Mailpit)

### 1. Start local infrastructure (once Docker is installed)
```bash
cp .env.example .env
docker compose up -d
```
- PostgreSQL: `localhost:5432`
- MinIO S3 API: `localhost:9000` (Console: `http://localhost:9001`)
- Mailpit SMTP: `localhost:1025` (Web UI: `http://localhost:8025`)

### 2. Run API & Worker
```bash
dotnet restore apps/EveryPOV.slnx
dotnet build apps/EveryPOV.slnx
dotnet run --project apps/api/EveryPOV.Api
# In a second terminal:
dotnet run --project apps/worker/EveryPOV.Worker
```
By default in development, `Storage:GoogleDrive:UseMock=true` and `Storage:Thumbnails:UseMock=true` persist files under `.local-data/` so you can develop and test end-to-end before configuring Google Cloud OAuth credentials or R2 keys.

### 3. Run Web App
```bash
cd apps/web
npm install
npm run dev
```
Open `http://localhost:3000`.

## Repository Layout

```text
everypov/
├── apps/
│   ├── EveryPOV.slnx     # Unified .NET 10 solution
│   ├── api/              # EveryPOV.Domain, Application, Infrastructure, Api
│   ├── worker/           # EveryPOV.Worker (.NET Worker Service)
│   └── web/              # Next.js App Router + TypeScript + Tailwind CSS
├── docs/                 # Architecture notes & Google Drive setup guide
├── tests/                # Automated unit & integration tests (upcoming)
├── docker-compose.yml
└── README.md
```

See [docs/architecture/google-drive-storage.md](docs/architecture/google-drive-storage.md) for Google Drive OAuth & resumable upload setup.
