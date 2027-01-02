import { getApiErrorMessage } from "@/libs/api";
import type { Locale } from "@/locales/dictionary";

const VIETNAMESE: Record<string, string> = {
    "Account is disabled": "Tài khoản đã bị khóa.",
    "Cannot delete the currently logged-in account": "Không thể xóa tài khoản đang đăng nhập.",
    "Email already taken": "Email này đã được sử dụng.",
    "Email is already confirmed": "Email của bạn đã được xác nhận.",
    "Google did not confirm this account": "Google không xác nhận được tài khoản này. Vui lòng thử lại.",
    "Invalid credentials": "Email hoặc mật khẩu không đúng.",
    "Password must contain at least 6 characters": "Mật khẩu cần ít nhất 6 ký tự.",
    "Password must contain at least 8 characters": "Mật khẩu cần ít nhất 8 ký tự.",
    "Registration is currently disabled": "Hiện chưa mở đăng ký tài khoản mới.",
    "Start the set-up first": "Hãy bắt đầu thiết lập lại từ đầu.",
    "The code is wrong or was already used": "Mã không đúng hoặc đã được dùng. Hãy chờ mã mới rồi thử lại.",
    "The confirmation link is invalid or has expired": "Liên kết xác nhận không hợp lệ hoặc đã hết hạn.",
    "The confirmation mail was already sent a few times. Try again in an hour.":
        "Email xác nhận đã được gửi vài lần. Hãy thử lại sau một giờ.",
    "The current password is wrong": "Mật khẩu hiện tại không đúng.",
    "The last administrator cannot delete this account":
        "Đây là quản trị viên toàn quyền cuối cùng nên không thể xóa. Hãy trao quyền cho người khác trước.",
    "The sign-in has expired. Start again.": "Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại từ đầu.",
    "Too many wrong attempts. Try again in 15 minutes or reset your password.":
        "Bạn đã nhập sai quá nhiều lần. Hãy thử lại sau 15 phút hoặc đặt lại mật khẩu.",
    "Two-step sign-in is already on": "Xác thực hai bước đã được bật.",
};

/** The services answer in English. People should read the reason in the language of the page. */
export function accountErrorText(error: unknown, locale: Locale, fallback: string) {
    const message = getApiErrorMessage(error, fallback);
    return locale === "vi" ? VIETNAMESE[message] ?? message : message;
}
