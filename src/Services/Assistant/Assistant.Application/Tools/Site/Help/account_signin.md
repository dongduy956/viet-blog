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
- Too many wrong passwords: after 10 wrong attempts within 15 minutes the account cannot be signed in to with a password for up to 15 minutes. Wait, or reset the password, which lifts the block at once.

Forgotten password
1. Open "Quên mật khẩu?" (Forgot password) or `/forgot-password`, enter the e-mail, press "Gửi hướng dẫn" (Send instructions).
2. The page always says the request was accepted, even if no account uses that e-mail. Check the spam folder and the spelling.
3. The mail contains a link and a 6-digit code. Both are valid for 10 minutes and work once. A new request cancels the earlier one. The code stops working after 5 wrong attempts.
4. On `/reset-password`, use the link or enter the code, type a new password (at least 8 characters) twice, press "Đổi mật khẩu" (Change password).
- Resetting the password signs out every device of the account, within about 15 minutes. Sign in again with the new password.

Change the password while signed in
- Open `/ca-nhan/bao-mat` "Bảo mật và tài khoản" (Security and account), section "Đổi mật khẩu" (Change password). Enter the current password and the new one twice. Other devices are signed out; this one stays signed in.
- An account created with Google has no password of its own. Use "Đặt mật khẩu qua email" there to set one.

Two-step sign-in ("Xác thực hai bước")
1. Open `/ca-nhan/bao-mat` and press "Bật xác thực hai bước". Enter your password.
2. Scan the code with an app such as Google Authenticator, Microsoft Authenticator or 1Password, and enter the 6 digits it shows.
3. Save the 10 recovery codes. They are shown only once, and each works one time.
- From then on every sign-in, with a password, an e-mail code or Google, also asks for the code from the app. Lost the phone? Choose "Dùng mã khôi phục" (Use a recovery code).
- Each code from the app can be used once, so wait for the next one if it is refused. After 10 wrong codes, wait up to 15 minutes.
- No phone and no recovery codes left: contact support through `/lien-he`.
- It can be switched off on the same page with the password.

Sign out
- Open the account menu and choose "Đăng xuất" (Sign Out).

Staff sign-in
- Staff use `/admin/login`, with a password or the tab "Mã OTP" (OTP Code): press "Gửi mã đăng nhập qua email" (Send sign-in code via email). The code has 6 digits, is valid 10 minutes and allows 5 wrong attempts. The reader page `/login` has no code option.
- The admin area opens only for accounts whose role grants at least one read permission. Others see `/admin/403`.

Google
- A Google button is shown on `/login` only when the site has it switched on. Facebook and Apple sign-in are not available.
