export interface MockAuthor {
    id: string;
    name: string;
    avatar: string;
    role?: string;
    bio?: string;
    location?: string;
    topics?: string;
    articlesCount?: number;
    followersCount?: string;
    mainTopicsCount?: number;
    isVerified?: boolean;
    socials?: {
        facebook?: string;
        instagram?: string;
        youtube?: string;
        linkedin?: string;
    };
}

export interface MockPost {
    id: string;
    slug: string;
    title: string;
    summary: string;
    content?: string;
    coverImage: string;
    category: {
        id: string;
        name: string;
        slug: string;
        color: string;
        bg: string;
        icon?: string;
    };
    author: MockAuthor;
    publishedAt: string;
    readingTimeMinutes: number;
    views?: number;
    likes?: number;
    isFeatured?: boolean;
    readProgress?: number;
    tags?: string[];
}

export const MOCK_AUTHORS: Record<string, MockAuthor> = {
    "nguyen-minh-anh": {
        id: "nguyen-minh-anh",
        name: "Nguyễn Minh Anh",
        avatar: "https://images.unsplash.com/photo-1534528741775-53994a69daeb?auto=format&fit=crop&w=400&q=80",
        role: "Tác giả & Nhà sáng tạo nội dung",
        bio: "Mình tin rằng một cuộc sống ý nghĩa được tạo nên từ những điều giản dị: một buổi sáng bình yên, một cuốn sách hay, những chuyến đi, và sự tử tế trong từng lựa chọn mỗi ngày.",
        location: "Hà Nội, Việt Nam",
        topics: "Viết về đời sống, cảm hứng",
        articlesCount: 52,
        followersCount: "12.4K",
        mainTopicsCount: 5,
        isVerified: true,
        socials: {
            facebook: "https://facebook.com",
            instagram: "https://instagram.com",
            youtube: "https://youtube.com",
            linkedin: "https://linkedin.com",
        },
    },
    "tran-hoang-nam": {
        id: "tran-hoang-nam",
        name: "Trần Hoàng Nam",
        avatar: "https://images.unsplash.com/photo-1507003211169-0a1dd7228f2d?auto=format&fit=crop&w=400&q=80",
        role: "Nhiếp ảnh gia & Blogger Du lịch",
        bio: "Du lịch, khám phá và chia sẻ góc nhìn về cuộc sống qua lăng kính nhiếp ảnh.",
        location: "TP. Hồ Chí Minh, Việt Nam",
        topics: "Phát triển bản thân, du lịch",
        articlesCount: 45,
        followersCount: "9.8K",
        mainTopicsCount: 4,
        isVerified: true,
    },
    "le-thao-vy": {
        id: "le-thao-vy",
        name: "Lê Thảo Vy",
        avatar: "https://images.unsplash.com/photo-1517841905240-472988babdf9?auto=format&fit=crop&w=400&q=80",
        role: "Tác giả sách & Reviewer",
        bio: "Đam mê đọc sách, lan tỏa văn hóa đọc và các kỹ năng phát triển tư duy tích cực.",
        location: "Đà Nẵng, Việt Nam",
        topics: "Du lịch, trải nghiệm & sách",
        articlesCount: 38,
        followersCount: "15.2K",
        mainTopicsCount: 3,
        isVerified: true,
    },
    "pham-quoc-bao": {
        id: "pham-quoc-bao",
        name: "Phạm Quốc Bảo",
        avatar: "https://images.unsplash.com/photo-1500648767791-00dcc994a43e?auto=format&fit=crop&w=400&q=80",
        role: "Kỹ sư công nghệ & Content Creator",
        bio: "Chia sẻ về công nghệ, ứng dụng AI và phương pháp tối ưu hóa cuộc sống hiện đại.",
        location: "Hà Nội, Việt Nam",
        topics: "Công nghệ, cuộc sống hiện đại",
        articlesCount: 29,
        followersCount: "8.1K",
        mainTopicsCount: 4,
        isVerified: false,
    },
    "hoang-yen": {
        id: "hoang-yen",
        name: "Hoàng Yến",
        avatar: "https://images.unsplash.com/photo-1544005313-94ddf0286df2?auto=format&fit=crop&w=400&q=80",
        role: "Chuyên gia Dinh dưỡng & Healthy Living",
        bio: "Hướng dẫn lối sống lành mạnh, chế độ ăn uống khoa học và cân bằng tinh thần.",
        location: "TP. Hồ Chí Minh, Việt Nam",
        topics: "Sức khỏe, lối sống lành mạnh",
        articlesCount: 61,
        followersCount: "21.6K",
        mainTopicsCount: 3,
        isVerified: true,
    },
    "nguyen-tran-minh": {
        id: "nguyen-tran-minh",
        name: "Nguyễn Trần Minh",
        avatar: "https://images.unsplash.com/photo-1472099645785-5658abf4ff4e?auto=format&fit=crop&w=400&q=80",
        role: "Cố vấn Tài chính Cá nhân",
        bio: "Chia sẻ kiến thức tài chính thông minh, đầu tư bền vững và tự do tài chính.",
        location: "Hà Nội, Việt Nam",
        topics: "Tài chính cá nhân, đầu tư",
        articlesCount: 33,
        followersCount: "11.3K",
        mainTopicsCount: 2,
        isVerified: false,
    },
};

export const MOCK_CATEGORIES = [
    {
        id: "doi-song",
        name: "Đời sống",
        slug: "doi-song",
        icon: "🍃",
        color: "#2d6a4f",
        bg: "bg-emerald-50 text-emerald-700 border-emerald-200",
    },
    {
        id: "suc-khoe",
        name: "Sức khỏe",
        slug: "suc-khoe",
        icon: "❤️",
        color: "#e02424",
        bg: "bg-rose-50 text-rose-600 border-rose-200",
    },
    {
        id: "phat-trien-ban-than",
        name: "Phát triển bản thân",
        slug: "phat-trien-ban-than",
        icon: "📊",
        color: "#7e22ce",
        bg: "bg-purple-50 text-purple-700 border-purple-200",
    },
    {
        id: "cong-nghe",
        name: "Công nghệ",
        slug: "cong-nghe",
        icon: "💻",
        color: "#2563eb",
        bg: "bg-blue-50 text-blue-600 border-blue-200",
    },
    {
        id: "du-lich",
        name: "Du lịch",
        slug: "du-lich",
        icon: "✈️",
        color: "#0284c7",
        bg: "bg-sky-50 text-sky-700 border-sky-200",
    },
    {
        id: "am-thuc",
        name: "Ẩm thực",
        slug: "am-thuc",
        icon: "☕",
        color: "#d97706",
        bg: "bg-amber-50 text-amber-700 border-amber-200",
    },
    {
        id: "sach",
        name: "Sách",
        slug: "sach",
        icon: "📖",
        color: "#0f766e",
        bg: "bg-teal-50 text-teal-700 border-teal-200",
    },
    {
        id: "tai-chinh",
        name: "Tài chính",
        slug: "tai-chinh",
        icon: "🪙",
        color: "#b45309",
        bg: "bg-yellow-50 text-yellow-800 border-yellow-200",
    },
];

export const MOCK_POSTS: MockPost[] = [
    {
        id: "song-cham-giua-the-gioi-voi-va",
        slug: "song-cham-giua-the-gioi-voi-va-tim-lai-binh-yen-trong-nhung-dieu-nho-be",
        title: "Sống chậm giữa thế giới vội vã: Tìm lại bình yên trong những điều nhỏ bé",
        summary:
            "Giữa nhịp sống hối hả, đôi khi chúng ta quên mất rằng hạnh phúc luôn hiện diện trong những điều giản dị. Bài viết này là một lời nhắc nhẹ nhàng để bạn dừng lại, hít thở và cảm nhận cuộc sống trọn vẹn hơn mỗi ngày.",
        coverImage:
            "https://images.unsplash.com/photo-1544717305-2782549b5136?auto=format&fit=crop&w=1200&q=80",
        category: {
            id: "doi-song",
            name: "ĐỜI SỐNG",
            slug: "doi-song",
            color: "#2d6a4f",
            bg: "bg-emerald-50 text-emerald-700",
        },
        author: MOCK_AUTHORS["nguyen-minh-anh"],
        publishedAt: "12 Tháng 4, 2024",
        readingTimeMinutes: 8,
        views: 3420,
        likes: 128,
        isFeatured: true,
        readProgress: 60,
        tags: ["#sốngchậm", "#bìnhyên", "#lốisống", "#hạnhphúc"],
    },
    {
        id: "5-thoi-quen-nho-giup-ban-thay-doi-cuoc-song-lon",
        slug: "5-thoi-quen-nho-giup-ban-thay-doi-cuoc-song-lon",
        title: "5 thói quen nhỏ giúp bạn thay đổi cuộc sống lớn",
        summary:
            "Những thói quen tưởng chừng đơn giản nhưng lại có sức mạnh tạo nên những thay đổi tích cực và bền vững trong cuộc sống hằng ngày.",
        coverImage:
            "https://images.unsplash.com/photo-1506744038136-46273834b3fb?auto=format&fit=crop&w=800&q=80",
        category: {
            id: "phat-trien-ban-than",
            name: "PHÁT TRIỂN BẢN THÂN",
            slug: "phat-trien-ban-than",
            color: "#7e22ce",
            bg: "bg-purple-50 text-purple-700",
        },
        author: MOCK_AUTHORS["tran-hoang-nam"],
        publishedAt: "10 Tháng 4, 2024",
        readingTimeMinutes: 6,
        views: 2890,
        likes: 95,
        isFeatured: true,
        readProgress: 100,
        tags: ["#thóiquen", "#pháttriểnbảnthân", "#tíchcực"],
    },
    {
        id: "bien-ngoi-nha-thanh-noi-chua-lanh",
        slug: "bien-ngoi-nha-thanh-noi-chua-lanh-sau-nhung-ngay-dai",
        title: "Biến ngôi nhà thành nơi chữa lành sau những ngày dài",
        summary:
            "Ngôi nhà không chỉ là nơi để ở, mà còn là chốn bình yên giúp bạn tái tạo năng lượng, cân bằng cảm xúc và tìm lại chính mình.",
        coverImage:
            "https://images.unsplash.com/photo-1513694203232-719a280e022f?auto=format&fit=crop&w=800&q=80",
        category: {
            id: "doi-song",
            name: "ĐỜI SỐNG",
            slug: "doi-song",
            color: "#2d6a4f",
            bg: "bg-emerald-50 text-emerald-700",
        },
        author: MOCK_AUTHORS["le-thao-vy"],
        publishedAt: "8 Tháng 4, 2024",
        readingTimeMinutes: 7,
        views: 1950,
        likes: 84,
        isFeatured: true,
        readProgress: 60,
        tags: ["#chữalành", "#khônggian", "#nhàđẹp"],
    },
    {
        id: "nhung-cung-duong-dep-nhat-viet-nam",
        slug: "nhung-cung-duong-dep-nhat-viet-nam-nen-trai-nghiem-it-nhat-mot-lan",
        title: "Những cung đường đẹp nhất Việt Nam nên trải nghiệm ít nhất một lần",
        summary:
            "Từ biển xanh, núi non hùng vĩ đến những con đường uốn lượn đầy thơ mộng. Việt Nam luôn có những hành trình khiến trái tim bạn rung động.",
        coverImage:
            "https://images.unsplash.com/photo-1507525428034-b723cf961d3e?auto=format&fit=crop&w=800&q=80",
        category: {
            id: "du-lich",
            name: "DU LỊCH",
            slug: "du-lich",
            color: "#0284c7",
            bg: "bg-sky-50 text-sky-700",
        },
        author: MOCK_AUTHORS["pham-quoc-bao"],
        publishedAt: "6 Tháng 4, 2024",
        readingTimeMinutes: 9,
        views: 4120,
        likes: 210,
        isFeatured: true,
        readProgress: 45,
        tags: ["#dulịch", "#việtnam", "#phượt", "#trảinghiệm"],
    },
    {
        id: "lam-viec-hieu-qua-hon-voi-ai",
        slug: "lam-viec-hieu-qua-hon-voi-nhung-cong-cu-ai-mien-phi",
        title: "Làm việc hiệu quả hơn với những công cụ AI miễn phí",
        summary:
            "Khám phá các công cụ AI hữu ích giúp bạn tiết kiệm thời gian, tăng năng suất và sáng tạo hơn trong công việc hàng ngày.",
        coverImage:
            "https://images.unsplash.com/photo-1498050108023-c5249f4df085?auto=format&fit=crop&w=800&q=80",
        category: {
            id: "cong-nghe",
            name: "CÔNG NGHỆ",
            slug: "cong-nghe",
            color: "#2563eb",
            bg: "bg-blue-50 text-blue-600",
        },
        author: MOCK_AUTHORS["nguyen-minh-anh"],
        publishedAt: "14 Tháng 4, 2024",
        readingTimeMinutes: 5,
        views: 3100,
        likes: 140,
        isFeatured: false,
        readProgress: 60,
        tags: ["#côngnghệ", "#AI", "#năngsuất"],
    },
    {
        id: "7-mon-an-lanh-manh-cho-ngay-ban-ron",
        slug: "7-mon-an-lanh-manh-cho-nhung-ngay-ban-ron",
        title: "7 món ăn lành mạnh cho những ngày bận rộn",
        summary:
            "Gợi ý những món ăn đơn giản, giàu dinh dưỡng, dễ chế biến dành cho người bận rộn nhưng vẫn muốn ăn uống lành mạnh.",
        coverImage:
            "https://images.unsplash.com/photo-1540420773420-3366772f4999?auto=format&fit=crop&w=800&q=80",
        category: {
            id: "am-thuc",
            name: "ẨM THỰC",
            slug: "am-thuc",
            color: "#d97706",
            bg: "bg-amber-50 text-amber-700",
        },
        author: MOCK_AUTHORS["hoang-yen"],
        publishedAt: "13 Tháng 4, 2024",
        readingTimeMinutes: 6,
        views: 2450,
        likes: 112,
        isFeatured: false,
        readProgress: 30,
        tags: ["#ẩmthực", "#healthy", "#dinhdưỡng"],
    },
    {
        id: "nhung-cuon-sach-giup-ban-hieu-minh-hon",
        slug: "nhung-cuon-sach-giup-ban-hieu-minh-hon",
        title: "Những cuốn sách giúp bạn hiểu mình hơn",
        summary:
            "Danh sách những cuốn sách truyền cảm hứng, giúp bạn sống chậm lại và hiểu rõ bản thân hơn mỗi ngày.",
        coverImage:
            "https://images.unsplash.com/photo-1497633762265-9d179a990aa6?auto=format&fit=crop&w=800&q=80",
        category: {
            id: "sach",
            name: "SÁCH",
            slug: "sach",
            color: "#0f766e",
            bg: "bg-teal-50 text-teal-700",
        },
        author: MOCK_AUTHORS["le-thao-vy"],
        publishedAt: "12 Tháng 4, 2024",
        readingTimeMinutes: 8,
        views: 1840,
        likes: 92,
        isFeatured: false,
        readProgress: 20,
        tags: ["#sách", "#đọcsách", "#tâmlý"],
    },
    {
        id: "bat-dau-ngay-moi-tran-day-nang-luong",
        slug: "bat-dau-ngay-moi-tran-day-nang-luong-voi-5-thoi-quen-don-gian",
        title: "Bắt đầu ngày mới tràn đầy năng lượng với 5 thói quen đơn giản",
        summary:
            "Những thói quen buổi sáng đơn giản nhưng hiệu quả giúp bạn có một ngày làm việc năng suất và tích cực hơn.",
        coverImage:
            "https://images.unsplash.com/photo-1506126613408-eca07ce68773?auto=format&fit=crop&w=800&q=80",
        category: {
            id: "suc-khoe",
            name: "SỨC KHỎE",
            slug: "suc-khoe",
            color: "#e02424",
            bg: "bg-rose-50 text-rose-600",
        },
        author: MOCK_AUTHORS["hoang-yen"],
        publishedAt: "11 Tháng 4, 2024",
        readingTimeMinutes: 6,
        views: 2900,
        likes: 135,
        isFeatured: false,
        readProgress: 70,
        tags: ["#sứckhỏe", "#nănglượng", "#thóiquen"],
    },
    {
        id: "kham-pha-phu-yen",
        slug: "kham-pha-phu-yen-vung-dat-cua-nhung-khung-hinh-dien-anh",
        title: "Khám phá Phú Yên – vùng đất của những khung hình điện ảnh",
        summary:
            "Gợi ý lịch trình 3 ngày 2 đêm khám phá những bãi biển hoang sơ, ẩm thực địa phương và con người thân thiện của xứ Nẫu.",
        coverImage:
            "https://images.unsplash.com/photo-1507525428034-b723cf961d3e?auto=format&fit=crop&w=800&q=80",
        category: {
            id: "du-lich",
            name: "DU LỊCH",
            slug: "du-lich",
            color: "#0284c7",
            bg: "bg-sky-50 text-sky-700",
        },
        author: MOCK_AUTHORS["pham-quoc-bao"],
        publishedAt: "10 Tháng 4, 2024",
        readingTimeMinutes: 7,
        views: 3200,
        likes: 165,
        isFeatured: false,
        readProgress: 45,
        tags: ["#phúyên", "#dulịch", "#biển"],
    },
    {
        id: "nghe-thuat-viet-nhat-ky",
        slug: "nghe-thuat-viet-nhat-ky-lang-nghe-chinh-minh-moi-ngay",
        title: "Nghệ thuật viết nhật ký: Lắng nghe chính mình mỗi ngày",
        summary:
            "Đọc sách là một cách tuyệt vời để lắng nghe chính mình, tìm lại sự bình yên và khám phá những góc nhìn mới về cuộc sống.",
        coverImage:
            "https://images.unsplash.com/photo-1517842645767-c639042777db?auto=format&fit=crop&w=800&q=80",
        category: {
            id: "doi-song",
            name: "ĐỜI SỐNG",
            slug: "doi-song",
            color: "#2d6a4f",
            bg: "bg-emerald-50 text-emerald-700",
        },
        author: MOCK_AUTHORS["nguyen-minh-anh"],
        publishedAt: "9 Tháng 4, 2024",
        readingTimeMinutes: 5,
        views: 2150,
        likes: 110,
        isFeatured: false,
        readProgress: 50,
        tags: ["#nhậtký", "#suynghĩ", "#tựsự"],
    },
];

export const MOCK_TRENDING_TAGS = [
    "#pháttriểnbảnthân",
    "#sốngchậm",
    "#dulịch",
    "#sứckhỏe",
    "#lifestyle",
    "#côngnghệ",
    "#ẩmthực",
    "#sách",
    "#tàichính",
    "#giađình",
    "#mốiquanhệ",
    "#họctập",
];

