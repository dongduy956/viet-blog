# Assistant Full Tools Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Cover every question a guest, reader or staff member can ask about VietBlog with read-only MCP tools.

**Architecture:** Tools stay in `Assistant.Application/Tools`, one class per group, calling the owning service with the caller's token. Missing data gets a new RPC in the owning service; time-range figures go through one flexible RPC in Reporting.

**Tech Stack:** .NET 10, gRPC, EF Core/PostgreSQL, ModelContextProtocol, Next.js.

**Spec:** [2027-01-01-assistant-full-tools-design.md](../specs/2027-01-01-assistant-full-tools-design.md)

## Global Constraints

- Tools are read-only, return `ToolResult<T>`, cap rows, and declare access with an attribute.
- Tool descriptions and errors are English with a few Vietnamese keywords. Dates are Vietnam time.
- No e-mail address, phone number, Telegram identity or recipient address in a tool result. Exception: the site's public contact addresses.
- Existing protobuf field numbers never change.

## Review Focus

- Person without the permission asks for a figure: gets "you need permission X", never "0" (Task 4).
- Names typed without diacritics or partially ("cong nghe"): still resolve to the category, tag, series or author (Task 3).
- Session expired while the page stays open: the question is still answered as the signed-in person (Task 5).
- Comment or feedback text holding an e-mail or phone number: masked before it reaches the AI (Task 4).
- Date ranges reversed, too long or in the future: a clear error the AI can correct, not a crash (Task 2).

## Tasks

- [x] **1. Close the comment permission gap.** `GrpcAuthorizationPolicy`: `ListAdminComments` 1, `UpdateCommentStatus` and `UpdateCommentStatuses` 4, `DeleteComment` and `DeleteComments` 8 on `comments`. Test: direct gRPC call without the bit is refused, with it succeeds.
- [x] **2. New RPCs**, each with a PostgreSQL test first:
  - Reporting `GetMetricReport(MetricReportQuery{metric, group_by, from, to, post_id, author_id, category_id, status, limit}) -> MetricReport{total, rows{key,label,value}}`
  - Post `MostViewedPostsQuery.metric`, `ListMyComments(MyCommentsQuery) -> CommentCatalog`, `GetReadingReport(ReadingReportQuery) -> ReadingReport`
  - Auth `ListFollowers(FollowingQuery) -> PublicUserCatalog`, `UserDetail.last_login_at`, `UserDetail.is_email_confirmed`
  - Notification `GetMyNewsletterSubscription(MyNewsletterQuery) -> MyNewsletterStatus`
  - Media `FileParams.sort_by`
- [x] **3. Public and personal tools** plus shared helpers (`ToolCall`, `NameMatch`, `PersonalData`, `[RequireSignIn]`, `[RequireStaff]`).
- [x] **4. Staff tools** and the leak test over every tool.
- [x] **5. Chat and client:** system prompt, model call limit, token refresh, chat in `/admin`, suggestions, labels.
- [x] **6. Configuration and docs:** service addresses, Compose, `feature-workflows.md`, `project-map.md`, `DEPLOYMENT.md`.
- [x] **7. Verify:** sample questions per tool, full assistant suite, live tool selection with the real model, end-to-end run through the Gateway.
