---
title_vi: Quản lý người dùng
title_en: Manage users
url: /admin/users
access: admin
---
Create (users create)
- `/admin/users` > "Thêm người dùng" (New User): avatar (up to 2 MB), e-mail, username, full name, roles, password and short bio. The form asks for at least 6 password characters; use 8 or more.
- E-mail and username must be unique. The account is active at once. No invitation is sent, so pass on the details safely.

Edit (users update)
- Change the same fields except the password, and switch "Kích hoạt tài khoản" (Account active) on or off.
- Nobody can see or set another user's password here. The user resets it at `/forgot-password`.
- Clearing the bio keeps the old text.
- The e-mail address of someone else can only be changed by a person who has every permission of that account, because a new address is enough to reset its password. Otherwise nothing is saved and the page says "Only a person who has every permission of this account can change its e-mail address". Ask a person with full access, or save the other fields with the old address.

Deactivate
- The user cannot sign in again and disappears from public author lists and followers' lists. An existing session ends within about 15 minutes.

Assign roles
- "Vai trò được gán" (Assigned roles) accepts several roles. Changing it needs roles read and roles update as well. It can also be done in `/admin/permissions`, view "Theo người dùng" (By user).
- Saving replaces the complete list of roles. New rights apply when the user signs in again, or within about 15 minutes.
- Permissions cannot be given to one person directly, only through roles.
- You can only give roles whose permissions you all have yourself. If that fails for a new user, the account exists already: do not create it again, ask a person with full access to assign the role.

Accounts with full access
- Only a person with full access can edit, deactivate or delete an account that has a full-access role such as the administrator role, or give and take that role. Everyone else gets "Only a person with full access can change accounts and roles that have full access".

Delete (users delete)
- One or several. You cannot delete yourself ("Không thể tự xóa tài khoản đang đăng nhập.").
- There is no restore, and the e-mail and username cannot be used again. Deactivating is usually the better choice.

Find users
- Search by username, name, e-mail, bio or role. Filter by status "Hoạt động" (Active) or "Tạm khóa" (Inactive), role and creation date. 50 per page. The list can be exported, and users can be imported.

Who changed an account
- `/admin/audit-logs` (audit_logs read) shows who created, changed or deleted an account or its roles, and when.

Accounts deleted by their owner
- A person can delete their own account at `/ca-nhan/bao-mat`. The name, e-mail and other details are removed and cannot be brought back. Posts and comments stay without the name.

Not recorded
- Sign-in history (only the last sign-in).
