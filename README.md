# Invoxa (backend)

AI-assisted invoice extraction and reconciliation for small businesses, built for a Lebanese context (USD/LBP, Arabic/English). This is the API. The web client is in a separate repo: [Invoxa-Client](https://github.com/JimmyOrval/Invoxa-Client).

Final-year capstone project, Haigazian University.

## What it does

1. A user uploads a document (invoice, purchase order, payment voucher, or bank record) as a PDF or photo.
2. A multimodal AI model (Gemini) extracts structured fields, in Arabic or English, printed or handwritten.
3. A person reviews the values next to the scan, corrects them if needed, and verifies the document. Nothing is approved automatically.
4. Plain backend code (not AI) links verified documents through a chain of reference numbers: purchase order → invoice → payment voucher → bank record.
5. Mismatches (amount differences, missing links, duplicate references, date anomalies) are raised as discrepancies for a person to resolve or dismiss with a note.

The point of the project is the reconciliation and the human review step, not just "AI reads a PDF".

## Design choices

- **Matching is deterministic code.** The AI never decides a link. Ambiguous matches go to a human.
- **Human in the loop.** Extraction confidence is unreliable, so review does not depend on it. Only missing required fields block verification, and every edit is logged with the old and new value.
- **"Explain this" only phrases facts that code computed.** The AI never calculates, and the real values are shown beside its wording.
- **Nothing is deleted through the API.** Rejecting voids a pending document, and an Admin can reopen a wrongly verified one. Audit rows are append-only.
- **Identity is separate from access.** Firebase proves who you are, and the `app_user` table decides what you can do. Deactivation takes effect on the next request.
- **Concurrent edits are caught** with PostgreSQL's `xmin` plus a document version sent by the client.

## Stack

.NET 8, clean architecture with CQRS (MediatR), PostgreSQL with EF Core (code-first), MinIO (file storage), Hangfire (background jobs), Firebase Auth (JWT), Gemini API, xUnit Testing.

## Project layout

```
Domain/          entities, enums, business rules
Application/     use cases (commands/queries), pure matching and review logic, ports
Infrastructure/  EF Core, MinIO, Hangfire jobs, Gemini clients, migrations
Presentation/    ASP.NET Core API, auth, error handling
UnitTests/
IntegrationTests/
```

## Running it locally

Prerequisites: .NET 8 SDK, Docker, a Firebase project, a Gemini API key.

```bash
# 1. Start PostgreSQL, Redis, and MinIO
docker compose up -d        # TODO: confirm the compose file location/name

# 2. Configure secrets (never committed)
cd Presentation
dotnet user-secrets set "Gemini:ApiKey" "<your key>"
dotnet user-secrets set "Gemini:Model" "<model name>"
dotnet user-secrets set "Auth:BootstrapAdminUid" "<Firebase UID of the first admin>"
# TODO: add the PostgreSQL connection string and MinIO keys, using the exact key names the code reads

# 3. Apply migrations
cd ..
dotnet ef database update --project Infrastructure --startup-project Presentation

# 4. Run the API
dotnet run --project Presentation
```

- `Firebase:ProjectId` and `Cors:AllowedOrigins` are in `Presentation/appsettings.json`. Change them for your own Firebase project and client origin.
- On first start, the user with `Auth:BootstrapAdminUid` is created as Admin. That Firebase user must already exist.
- Swagger is available, and its Authorize button takes a Firebase ID token.
- The Hangfire dashboard is at `/hangfire` (local requests only).

## Tests

```bash
dotnet test
```

224 unit tests and 16 integration tests. The integration tests use the real development database, so they need Docker running, user-secrets configured, and migrations applied. Each test seeds its own rows and deletes them.

## How well does it work?

Honest numbers from the project report:

- On 26 self-made documents (mostly clean, handwriting on one), 208 of 208 fields were read correctly. That is a small sample and does not prove general accuracy.
- A timed four-document chain took about 1.5 minutes in Invoxa against about 12.5 minutes by hand.
- AI-reported confidence was not reliable: it stayed around 95% on a blurry document with wrong digits. That is why review does not depend on it.

## Known limitations

- Single business only (no multi-tenancy).
- One voucher pays one invoice, and links are one-to-one.
- Bank records are single transactions, not full statements.
- `Other` currency (anything besides USD/LBP) is never compared or summed. It is always sent to a human.
- No document deletion, role change, or user deletion by design.
- The free Gemini tier may use submitted data, so use only fictional or self-made documents.
