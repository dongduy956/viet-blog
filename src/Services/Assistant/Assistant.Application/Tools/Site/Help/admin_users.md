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

Deactivate
- The user cannot sign in again and disappears from public author lists and followers' lists. An existing session may continue for a while.

Assign roles
- "Vai trò được gán" (Assigned roles) accepts several roles. Changing it needs roles read and roles update as well. It can also be done in `/admin/permissions`, view "Theo người dùng" (By user).
- Saving replaces the complete list of roles. New rights apply when the user signs in again, or within about 15 minutes.
- Permissions cannot be given to one person directly, only through roles.

Delete (users delete)
- One or several. You cannot delete yourself ("Không thể tự xóa tài khoản đang đăng nhập.").
- There is no restore, and the e-mail and username cannot be used again. Deactivating is usually the better choice.

Find users
- Search by username, name, e-mail, bio or role. Filter by status "Hoạt động" (Active) or "Tạm khóa" (Inactive), role and creation date. 50 per page. The list can be exported, and users can be imported.

Not recorded
- Sign-in history (only the last sign-in), devices, IP addresses, or who changed an account.
