# Admin Reports Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Replace the crowded admin dashboard with a short overview and six focused reports.

**Architecture:** Reporting and Jobs supply the missing figures through the existing Gateway route table. The Client turns figures into one plain sentence per report in a pure module (`libs/adminReports.ts`), and every report page uses one shared shell.

**Tech Stack:** .NET 10, gRPC, EF Core/PostgreSQL, Next.js 16, SWR, Bun tests.

**Spec:** [2027-01-01-admin-reports-design.md](../specs/2027-01-01-admin-reports-design.md)

## Global Constraints

- Existing protobuf field numbers never change.
- Days are Vietnam days (UTC+7) in every Reporting dashboard.
- At most 4 figures, 1 chart and 1 detail list per report. No comparison for data that Jobs deletes after 24 hours.
- Interface text exists in Vietnamese and English.
- Protobuf JSON leaves out zeros and empty lists, so the Client treats every figure as optional.

## Review Focus

- One source fails: the overview says it could not check everything, never "all is well" (Task 4).
- A view between 00:00 and 07:00 Vietnam time counts for that day (Task 1).
- Previous period is 0 or very small: no "Infinity%" and no "+1200%" (Task 4).
- Person without the right opens a report URL directly: refused, and the menu does not show it (Tasks 2, 3, 5).
- Service does not answer: shown as down within a few seconds instead of failing the whole page (Task 2).

## Tasks

- [x] **1. Vietnam days and previous period in Reporting.** New `ReportPeriod(int requestedDays)` in `Reporting.Application/Services` with `Days`, `Now`, `Start`, `PreviousStart`, `Dates` and `const int OffsetHours = 7`, used by the five dashboards and `MetricReportService`. Proto: `AdminIdentityDashboard.previous_new_users = 16`, `AdminMediaDashboard.previous_totals = 22`, `AdminNotificationDashboard.previous_totals = 32`. Tests: a record at Vietnam midnight belongs to today and one second earlier to yesterday; previous totals cover exactly the period before.
- [x] **2. Service status.** `ReportingGrpcService.GetSystemHealth(SystemHealthQuery) returns (SystemHealth)`, implemented by `SystemHealthService` with a 3-second limit per service and status `healthy`, `unhealthy` or `unreachable`. Needs `settings:1`. `ServiceAddresses` in Reporting appsettings and Compose. Route `GET /api/admin/dashboard/system`. Tests: answering, not serving and unreachable services; 403 without the right.
- [x] **3. Import and export summary.** `JobGrpcService.GetTransferSummary(TransferSummaryQuery) returns (TransferSummary)`, implemented by `TransferSummaryService`. Needs `settings:1`. Counts `waiting`, `running`, `completed`, `failed`, `with_row_errors`, plus `retention_hours` and the latest failed jobs. Route `GET /api/admin/dashboard/transfers`. Tests: jobs of all people are counted, broadcasts are not, no file name is returned, 403 without the right.
- [x] **4. Sentences.** `src/Client/libs/adminReports.ts`: `changeText`, one verdict function per report returning `{ tone, text }`, and `attentionItems`. Tests in `tests/Client/adminReports.test.ts`.
- [x] **5. Menu, rights and breadcrumbs.** `_layout/reports.ts` with `reportSections(access, locale)`, entries in `permissions.ts`, `menuItems.tsx` and `workspace.ts`. Tests in the existing menu, permission and workspace suites.
- [x] **6. Pages.** Shared `ReportPage` shell, six pages in `app/admin/reports`, new `app/admin/page.tsx`. Remove components, helpers and dictionary keys that only the old page used.
- [x] **7. Documentation.** Assistant help (`admin_dashboard.md`, `admin_overview.md`), `docs/project-map.md`, `docs/data-flows.md`, and the missing `docs/reports.md` that the project map already links to.
- [x] **8. Check.** Reporting, Jobs, Gateway and Assistant tests, all Client tests, type check, lint, build, then the real pages in a browser on desktop and phone width.
