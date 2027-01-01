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
- posts: 1, 2, 4, 8, 16. categories, tags, series, media, users, roles: 1, 2, 4, 8. comments and notifications: 1, 4, 8. settings: 1, 4.
- Publish currently has no effect. Publishing needs posts create for a new post or posts update for an existing one.
- Sending a broadcast needs notifications update. Import needs create and update of the module.

Effective permissions
- All active roles of a user are added together. One role cannot take away what another gives. There are no personal exceptions.
- "Nguồn cấp quyền" (Granting roles) shows which role gives each right.
- New rights apply at the next sign-in, or within about 15 minutes when the session renews.

System role
- The built-in administrator role has full access. The admin pages do not allow editing or deleting it.

Needed permissions
- roles read to open both pages, create to add, update to edit roles and save permissions, delete to remove. The view by user also needs users read, and users update to assign.

Common problems
- A user sees `/admin/403`: no role, an inactive role, or no read permission for that page.
- A role whose code has lowercase letters or digits (for example from an import) cannot be saved in the edit form, because the form rejects its code. Its permissions can still be set.
