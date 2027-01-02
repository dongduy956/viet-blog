import { describe, expect, test } from "bun:test";
import { createElement } from "../../src/Client/node_modules/react";
import { renderToStaticMarkup } from "../../src/Client/node_modules/react-dom/server";
import { MarkdownRenderer } from "../../src/Client/components/public/MarkdownRenderer";
import { LanguageProvider } from "../../src/Client/contexts/LanguageContext";
import { MAX_MEDIA_SIZE, uploadImages } from "../../src/Client/libs/imageUpload";

const cdn = "https://res.cloudinary.com/demo/image/upload/v1/vietblog/a.png";
const render = (content: string, linksInNewTab = false) => renderToStaticMarkup(
    createElement(LanguageProvider, null, createElement(MarkdownRenderer, { content, linksInNewTab })));
const file = (name: string, type = "image/png", size = 3) => new File([new Uint8Array(size)], name, { type });

describe("images inside an article", () => {
    test("a CDN image is shown in a size that fits the reader's screen", () => {
        const html = render(`Before ![A *small* cat](${cdn}) after **bold**`);
        expect(html).toContain('alt="A *small* cat"');
        expect(html).toContain("c_limit,w_1600,f_auto,q_auto/v1/vietblog/a.png");
        expect(html).toContain("c_limit,w_1080,f_auto,q_auto/v1/vietblog/a.png");
        expect(html).toContain("Before ");
        expect(html).toContain("bold</strong>");
        expect(html).not.toContain("![");
    });

    test("older images inside the content and images from other sites still show", () => {
        for (const src of ["data:image/png;base64,AQID", "https://example.com/a_b*c.jpg", "/images/a.svg"])
            expect(render(`![](${src} 'title')`)).toContain(`src="${src}"`);
    });

    test("unsafe addresses and images in code stay as text", () => {
        expect(render("![x](javascript:alert)")).not.toContain("<img");
        expect(render("`![x](/a.png)`")).not.toContain("<img");
        expect(render("```\n![x](/a.png)\n```")).not.toContain("<img");
    });
});

describe("links inside an article", () => {
    test("links to this site stay in the tab, links to other sites open a new one", () => {
        const internal = render("See [the **next** post](/posts/next) now");
        expect(internal).toContain('href="/posts/next"');
        expect(internal).toContain("next</strong> post</a> now");
        expect(internal).not.toContain("_blank");

        const external = render('[Docs](https://example.com/a_(b)?x=1&y=*2* "Title")');
        expect(external).toContain('href="https://example.com/a_(b)?x=1&amp;y=*2*"');
        expect(external).toContain('target="_blank" rel="noopener noreferrer"');
        expect(render("[x](//example.com)")).toContain("_blank");
    });

    test("section, mail and phone links do not open a tab", () => {
        for (const href of ["#phan-1", "mailto:a@b.vn", "tel:+84123"]) {
            const html = render(`[x](${href})`);
            expect(html).toContain(`href="${href}"`);
            expect(html).not.toContain("_blank");
        }
    });

    test("works inside bold text, lists, tables and around an image", () => {
        for (const content of ["**[x](/a)**", "*[x](/a)*", "- [x](/a)", "> [x](/a)", "| h |\n| - |\n| [x](/a) |", "## [x](/a)"])
            expect(render(content)).toMatch(/<a [^>]*href="\/a"[^>]*>x<\/a>/);
        expect(render("[![cat](/cat.png)](/a)")).toMatch(/<a [^>]*href="\/a"[^>]*><picture><img src="\/cat.png" alt="cat"/);
    });

    test("unsafe addresses and links in code stay as text", () => {
        for (const content of ["[x](javascript:alert(1))", "[x](JAVASCRIPT:alert)", "[x](data:text/html,1)", "`[x](/a)`", "- [ ] task"])
            expect(render(content)).not.toContain("<a ");
    });

    test("the preview keeps the editor open", () => {
        expect(render("[x](/a)", true)).toContain('target="_blank"');
    });
});

describe("uploading images from the editor", () => {
    test("keeps the order, reports progress and carries on after a failure", async () => {
        const progress: number[] = [];
        const result = await uploadImages(
            [file("1.png"), file("2.png"), file("3.png")],
            async item => {
                if (item.name === "2.png") throw new Error("offline");
                return { url: `/${item.name}` };
            },
            current => progress.push(current),
        );
        expect(result.urls).toEqual(["/1.png", "/3.png"]);
        expect(result.failed.map(item => item.name)).toEqual(["2.png"]);
        expect(progress).toEqual([1, 2, 3]);
    });

    test("does not send files the server would refuse", async () => {
        const sent: string[] = [];
        const result = await uploadImages(
            [file("a.pdf", "application/pdf"), file("b.svg", "image/svg+xml"), file("empty.png", "image/png", 0),
                file("big.png", "image/png", MAX_MEDIA_SIZE + 1), file("max.png", "image/png", MAX_MEDIA_SIZE)],
            async item => { sent.push(item.name); return { url: "/ok" }; },
        );
        expect(sent).toEqual(["max.png"]);
        expect(result.failed.map(item => [item.name, item.invalid])).toEqual(
            [["a.pdf", true], ["b.svg", true], ["empty.png", true], ["big.png", true]]);
    });
});
