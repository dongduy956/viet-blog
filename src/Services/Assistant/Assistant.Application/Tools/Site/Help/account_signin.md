---
title_vi: Đăng nhập và mật khẩu
title_en: Sign in and passwords
url: /login
access: public
---
Sign in with a password
- Open `/login`, enter "Email hoặc tên đăng nhập" (Email or username) and "Mật khẩu" (Password), press "Đăng nhập" (Sign In).
- E-mail is not case-sensitive. The username must be typed exactly, including upper and lower case.
- "Ghi nhớ đăng nhập" (Remember me) is on by default. When it is off, the sign-in lasts only until the browser tab is closed.

Errors
- "Invalid credentials": wrong e-mail, username or password.
- "Account is disabled": an administrator deactivated the account. Contact support through `/lien-he`.

Forgotten password
1. Open "Quên mật khẩu?" (Forgot password) or `/forgot-password`, enter the e-mail, press "Gửi hướng dẫn" (Send instructions).
2. The page always says the request was accepted, even if no account uses that e-mail. Check the spam folder and the spelling.
3. The mail contains a link and a 6-digit code. Both are valid for 10 minutes and work once. A new request cancels the earlier one. The code stops working after 5 wrong attempts.
4. On `/reset-password`, use the link or enter the code, type a new password (at least 8 characters) twice, press "Đổi mật khẩu" (Change password).
- There is no separate "change password" form in the profile. Use the forgotten-password steps to change it.
- Changing the password signs out every device of the account, within about 15 minutes. Sign in again with the new password.

Sign out
- Open the account menu and choose "Đăng xuất" (Sign Out).

Staff sign-in
- Staff use `/admin/login`, with a password or the tab "Mã OTP" (OTP Code): press "Gửi mã đăng nhập qua email" (Send sign-in code via email). The code has 6 digits, is valid 10 minutes and allows 5 wrong attempts. The reader page `/login` has no code option.
- The admin area opens only for accounts whose role grants at least one read permission. Others see `/admin/403`.

Google, Facebook and Apple sign-in are not available.
