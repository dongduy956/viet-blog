import { NextResponse, type NextRequest } from "next/server";
import { openShortLink, SHORT_LINK_PAGES } from "@/services/shortLink.server";

// The capital letter is for addresses typed from print. Codes ignore case as well.
export const config = { matcher: ["/s/:path+", "/S/:path+"] };

/** Opens short links. A route handler could redirect too, but not show a page with status 404 or 410. */
export async function proxy(request: NextRequest) {
    if (request.method !== "GET" && request.method !== "HEAD") return NextResponse.next();

    const [, , code, ...rest] = request.nextUrl.pathname.split("/");
    if (rest.length > 0) return NextResponse.redirect(new URL(`/s/${code}`, request.nextUrl));

    const headers = { "Cache-Control": "no-store" };
    const answer = await openShortLink(code, request.method, request.headers, request.nextUrl);
    if ("target" in answer) return NextResponse.redirect(answer.target, { status: 302, headers });
    return NextResponse.rewrite(new URL(`/s/${code}/${answer.page}`, request.nextUrl), {
        status: SHORT_LINK_PAGES[answer.page],
        headers,
    });
}
