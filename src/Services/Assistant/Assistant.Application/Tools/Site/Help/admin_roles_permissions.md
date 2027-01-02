---
title_vi: Vai trò và phân quyền
title_en: Roles and permissions
url: /admin/permissions
access: admin
---
Create a role
1. `/admin/roles` > "Tạo vai trò" (New Role): role code (uppercase letters and underscores), name, description.
2. A new role has no permissions. Open `/admin/permissions`, view "Theo vai trò" (By role), tick cells, rows or columns, then press "Lưu phân quyền" (Save permissions). "Hoàn tác" (Discard) cancels unsaved changes.
3. Assign it in `/admin/users`, or in the view "Theo người dùng" (By user).

Actions and their bit values
- read 1, create 2, update 4, delete 8, publish 16. A sum combines them: 5 is read and update, 15 is everything except publish.

Modules
- posts: 1, 2, 4, 8, 16. categories, tags, series, media, short_links, users, roles: 1, 2, 4, 8. comments and notifications: 1, 4, 8. settings: 1, 4. audit_logs: 1 only, the page `/admin/audit-logs`.
- posts publish allows changing the status (publish, schedule, unpublish or archive) and managing posts written by other people. Without it a person can edit, delete and restore only their own posts. It is used together with posts create for a new post or posts update for an existing one.
- Sending a broadcast needs notifications update. Import needs create and update of the module.

Effective permissions
- All active roles of a user are added together. One role cannot take away what another gives. There are no personal exceptions.
- "Nguồn cấp quyền" (Granting roles) shows which role gives each right.
- New rights apply at the next sign-in, or within about 15 minutes when the session renews.

System role
- The built-in administrator role has full access. Nobody can edit or delete it or change its permissions.
- Other roles with full access can be changed, given and taken only by a person who has full access.
- A role that is switched off gives no rights, and that includes full access.

Giving permissions
- You can only give permissions that you have yourself. This applies to ticking permissions of a role, assigning a role to a user and switching a role on again. Cells you cannot tick are greyed out. What a role or user already has can be kept or taken away.
- "You can only give permissions that you have yourself" means the role allows more than you may do. Ask a person with full access.

Needed permissions
- roles read to open both pages, create to add, update to edit roles and save permissions, delete to remove. The view by user also needs users read, and users update together with roles update to assign.

Common problems
- A user sees `/admin/403`: no role, an inactive role, or no read permission for that page.
- A role whose code has lowercase letters or digits (for example from an import) cannot be saved in the edit form, because the form rejects its code. Its permissions can still be set.
