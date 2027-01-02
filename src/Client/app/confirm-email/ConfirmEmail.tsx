"use client";

import { LinkActionPage } from "@/components/public/LinkActionPage";
import { confirmEmail } from "@/services/accountSecurityService";

export function ConfirmEmail() {
  return (
    <LinkActionPage
      title={["Xác nhận email của bạn", "Confirm your e-mail address"]}
      intro={["Bấm nút bên dưới để xác nhận địa chỉ email này thuộc về bạn.", "Press the button to confirm that this address is yours."]}
      button={["Xác nhận email", "Confirm e-mail address"]}
      doneTitle={["Email đã được xác nhận", "Your e-mail address is confirmed"]}
      done={["Cảm ơn bạn. Tài khoản của bạn đã sẵn sàng.", "Thank you. Your account is ready."]}
      failed={["Liên kết không hợp lệ hoặc đã hết hạn. Hãy đăng nhập và gửi lại email xác nhận trong mục Bảo mật và tài khoản.", "The link is invalid or has expired. Sign in and send a new one from Security and account."]}
      next={{ href: "/ca-nhan", label: ["Đến trang cá nhân", "Go to your profile"] }}
      run={confirmEmail}
    />
  );
}
