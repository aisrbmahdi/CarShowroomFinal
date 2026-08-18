using System;
using System.Collections.Generic;
using CarShowroom.Models;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    public static class EntertainmentContentCatalog
    {
        public static int DaySeed(int salt = 0)
        {
            return (int)DateTime.UtcNow.Date.Subtract(DateTime.MinValue.Date).TotalDays + salt;
        }

        public static string PickDaily(IReadOnlyList<string> items, int salt = 0)
        {
            if (items.Count == 0) return string.Empty;
            return items[DaySeed(salt) % items.Count];
        }

        public static readonly List<string> SellerTips = new()
        {
            "قبل از قیمت‌گذاری، ۳ آگهی مشابه همان مدل را در بازار چک کنید.",
            "مشتری که امروز تماس نگرفت، فردا ممکن است با رقیب قرار بگذارد — یک پیام کوتاه بفرستید.",
            "خودروی با رنگ نامتعارف را زودتر قیمت‌گذاری کنید؛ معمولاً دیرتر فروش می‌رود.",
            "پارکینگ شلوغ = فشار روانی روی مشتری؛ خودروهای قدیمی را جلوی چشم نگه ندارید.",
            "هنگام مذاکره، اول بپرسید «برای چه استفاده‌ای می‌خواهید؟» نه «چقدر پول دارید؟»",
            "عکس‌های روشن و از چهار زاویه، زمان فروش را کوتاه می‌کند.",
            "اگر مشتری گفت «بعداً می‌آیم»، یک دلیل مشخص برای بازگشت بدهید (تست ران، بیمه، قسط).",
            "سرویس و کارواش قبل از تحویل، ارزش افزوده واقعی ایجاد می‌کند.",
            "در پایان ماه، تخفیف‌های کوچک هدفمند بهتر از تخفیف عمومی است.",
            "مشتری قبلی بهترین منبع معرفی است — بعد از فروش یک تماس تشکر داشته باشید.",
            "خودروی بدون برگه کارشناسی، مشتری را مردد می‌کند.",
            "قیمت روی شیشه را با قیمت واقعی مذاکره قاطع جدا کنید.",
            "صبح‌ها تماس‌های پیگیری را انجام دهید؛ پاسخ‌گویی بهتر است.",
            "دو خودروی هم‌رده کنار هم نگذارید؛ مشتری گیج می‌شود.",
            "برای خودروی کم‌کارکرد، سال تولید و کارکرد را همزمان برجسته کنید."
        };

        public static readonly List<string> Fortunes = new()
        {
            "امروز یک تماس کوتاه می‌تواند فروش هفته را عوض کند ☀️",
            "اگر صبر کنی، مشتری جدی خودش برمی‌گردد — پیگیری ملایم یادت نره.",
            "روز خوب برای قیمت‌گذاری مجدد خودروهای راکد است.",
            "یک مشتری «نه» گفتن امروز، فردا «بله» می‌گوید.",
            "انرژی مثبت شما روی مذاکره اثر مستقیم دارد.",
            "خودرویی که فکر می‌کردی دیر فروش می‌رود، امروز شانس دارد.",
            "کم حرف بیشتر بشنوی — امروز نکته مهم از مشتری می‌گیری.",
            "یادداشت یادآوری را فراموش نکن؛ جزئیات کوچک فروش را می‌سازد.",
            "امروز روز مناسب برای تمیزکاری پارکینگ و چیدمان است.",
            "یک لبخند در پاسخ تلفنی، اعتماد را دو برابر می‌کند."
        };

        public static T PickItem<T>(IReadOnlyList<T> items, int salt = 0)
        {
            if (items == null || items.Count == 0) return default!;
            return items[DaySeed(salt) % items.Count];
        }

        public static EntertainmentCultureViewModel BuildCulturePage()
            => EntertainmentCultureRotation.BuildCulturePage();

        public static readonly List<(string Name, string Slug)> RadioPicks = new()
        {
            ("رادیو اقتصاد", "radioeghtesad"),
            ("رادیو ایران", "radioiran"),
            ("رادیو پیام", "radiopayam"),
            ("رادیو صبا", "radiosaba"),
            ("رادیو گفتگو", "radiogoftogo"),
        };

        public static readonly List<EntertainmentOccasionItem> Occasions = new()
        {
            new() { Title = "پایان ماه — فشار فروش", Hint = "تخفیف هدفمند و پیگیری مشتریان راکد", Icon = "bi-calendar-check" },
            new() { Title = "تعطیلات نوروز", Hint = "آماده‌سازی پارکینگ و پیش‌فروش", Icon = "bi-flower1" },
            new() { Title = "شروع سال تحصیلی", Hint = "خودروهای اقتصادی پرطرفرد می‌شوند", Icon = "bi-mortarboard" },
            new() { Title = "تابستان — سفر", Hint = "شاسی‌بلند و خانوادگی را برجسته کنید", Icon = "bi-sun" },
            new() { Title = "ماه صفر", Hint = "بازار کمی سنگین‌تر — صبر و پیگیری", Icon = "bi-moon" },
            new() { Title = "جمعه‌ها", Hint = "مراجعه حضوری بیشتر — پارکینگ را مرتب نگه دارید", Icon = "bi-calendar-week" },
        };

        public static IReadOnlyList<EntertainmentStoryItem> Stories => EntertainmentCultureLibrary.Stories;

        public static List<EntertainmentPriceChallengeItem> GetPriceChallenges()
        {
            return new List<EntertainmentPriceChallengeItem>
            {
                new() { Name = "پژو ۲۰۶", Year = "۱۴۰۱", Color = "سفید", PriceMillion = 520, Hint = "هاچبک اقتصادی", SilhouetteHue = "#3b82f6" },
                new() { Name = "دنا پلاس", Year = "۱۴۰۲", Color = "خاکستری", PriceMillion = 780, Hint = "سدان خانوادگی ایرانی", SilhouetteHue = "#6366f1" },
                new() { Name = "تیبا ۲", Year = "۱۴۰۰", Color = "مشکی", PriceMillion = 380, Hint = "اقتصادی و پرفروش", SilhouetteHue = "#0ea5e9" },
                new() { Name = "سمند EF7", Year = "۱۴۰۱", Color = "نقره‌ای", PriceMillion = 450, Hint = "سدان ملی", SilhouetteHue = "#64748b" },
                new() { Name = "کوییک R", Year = "۱۴۰۲", Color = "قرمز", PriceMillion = 410, Hint = "شهری و کم‌مصرف", SilhouetteHue = "#ef4444" },
                new() { Name = "تارا", Year = "۱۴۰۲", Color = "سفید", PriceMillion = 620, Hint = "سدان جدید ایران‌خودرو", SilhouetteHue = "#14b8a6" },
                new() { Name = "شاهین", Year = "۱۴۰۱", Color = "آبی", PriceMillion = 590, Hint = "محصول سایپا", SilhouetteHue = "#2563eb" },
                new() { Name = "هایما S7", Year = "۱۴۰۰", Color = "مشکی", PriceMillion = 1100, Hint = "شاسی‌بلند", SilhouetteHue = "#1e293b" },
                new() { Name = "جک J4", Year = "۱۴۰۱", Color = "سفید", PriceMillion = 720, Hint = "سدان چینی", SilhouetteHue = "#8b5cf6" },
                new() { Name = "پاسات", Year = "۲۰۱۸", Color = "مشکی", PriceMillion = 2800, Hint = "وارداتی اروپایی", SilhouetteHue = "#334155" },
            };
        }

        public static List<EntertainmentGuessCarItem> GetGuessCars()
        {
            return new List<EntertainmentGuessCarItem>
            {
                new() { Brand = "ایران‌خودرو", Model = "پژو ۲۰۶", Hint = "هاچبک محبوب با طراحی فرانسوی", SilhouetteHue = "#3b82f6", Emoji = "🚗" },
                new() { Brand = "ایران‌خودرو", Model = "دنا", Hint = "سدان ملی با موتور EF7", SilhouetteHue = "#6366f1", Emoji = "🚙" },
                new() { Brand = "سایپا", Model = "تیبا", Hint = "کوچک و اقتصادی", SilhouetteHue = "#0ea5e9", Emoji = "🚘" },
                new() { Brand = "سایپا", Model = "کوییک", Hint = "شاسی کوتاه شهری", SilhouetteHue = "#ef4444", Emoji = "🏎️" },
                new() { Brand = "ایران‌خودرو", Model = "سمند", Hint = "سدان باسابقه ملی", SilhouetteHue = "#64748b", Emoji = "🚗" },
                new() { Brand = "ایران‌خودرو", Model = "رانا", Hint = "سدان جایگزین سمند", SilhouetteHue = "#14b8a6", Emoji = "🚙" },
                new() { Brand = "سایپا", Model = "شاهین", Hint = "جدیدترین سدان سایپا", SilhouetteHue = "#2563eb", Emoji = "🚘" },
                new() { Brand = "ایران‌خودرو", Model = "تارا", Hint = "سدان مدرن IKCO", SilhouetteHue = "#10b981", Emoji = "🚗" },
                new() { Brand = "مدیران", Model = "هایما S7", Hint = "شاسی‌بلند چینی", SilhouetteHue = "#1e293b", Emoji = "🚙" },
                new() { Brand = "کرمان موتور", Model = "جک J4", Hint = "سدان چینی اقتصادی", SilhouetteHue = "#8b5cf6", Emoji = "🚘" },
            };
        }

        public static List<EntertainmentQuizItem> GetQuizBank()
        {
            return new List<EntertainmentQuizItem>
            {
                new() { Question = "کدام معمولاً زودتر فروش می‌رود؟", Options = new() { "خودروی پرفروش و معروف", "رنگ بسیار خاص", "بدون عکس" }, CorrectIndex = 0 },
                new() { Question = "اولین سوال خوب در مذاکره؟", Options = new() { "برای چه استفاده می‌خواهید؟", "چقدر پول دارید؟", "چرا اینجا نیامدید؟" }, CorrectIndex = 0 },
                new() { Question = "برگه کارشناسی معتبر چه اثری دارد؟", Options = new() { "افزایش اعتماد", "کاهش قیمت", "بدون اثر" }, CorrectIndex = 0 },
                new() { Question = "پایان ماه در نمایشگاه معمولاً؟", Options = new() { "فشار فروش بیشتر", "تعطیلی", "کاهش مراجعه" }, CorrectIndex = 0 },
                new() { Question = "۲ + ۲ × ۳ چند می‌شود؟", Options = new() { "۸", "۱۲", "۶" }, CorrectIndex = 0 },
                new() { Question = "خودروی راکد در پارکینگ؟", Options = new() { "پیگیری و بررسی قیمت", "نادیده گرفتن", "پنهان کردن" }, CorrectIndex = 0 },
                new() { Question = "بهترین منبع مشتری جدید؟", Options = new() { "معرفی مشتری قبلی", "تبلیغ شانسی", "انتظار" }, CorrectIndex = 0 },
                new() { Question = "عکس با نور طبیعی؟", Options = new() { "کمک به فروش", "بی‌اثر", "زیان‌آور" }, CorrectIndex = 0 },
                new() { Question = "بیمه بدنه برای مشتری؟", Options = new() { "آرامش خرید", "اجباری قانونی", "بدون فایده" }, CorrectIndex = 0 },
                new() { Question = "قیمت روی شیشه باید؟", Options = new() { "واقعی یا نزدیک واقعی", "خیلی بالا برای مذاکره", "خالی" }, CorrectIndex = 0 },
                new() { Question = "تماس پیگیری بهتر است؟", Options = new() { "صبح زود", "نیمه‌شب", "بدون پیگیری" }, CorrectIndex = 0 },
                new() { Question = "شاسی‌بلند در تابستان؟", Options = new() { "برای سفر پرطرفدار", "بدون تقاضا", "فقط شهری" }, CorrectIndex = 0 },
            };
        }

        public static EntertainmentOccasionItem PickOccasion()
        {
            var list = Occasions;
            return list[DaySeed() % list.Count];
        }

        public static EntertainmentStoryItem PickStory()
            => EntertainmentCultureRotation.PickWeekly(Stories, 5);

        public static readonly List<(int Points, string Id, string Label)> BadgeDefs = new()
        {
            (50, "starter", "ستاره تازه‌وارد"),
            (200, "bronze", "فروشنده برنزی"),
            (500, "silver", "فروشنده نقره‌ای"),
            (1000, "gold", "فروشنده طلایی"),
            (2000, "legend", "افسانه نمایشگاه"),
        };
    }
}
