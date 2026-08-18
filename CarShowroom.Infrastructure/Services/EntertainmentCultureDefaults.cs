using System.Collections.Generic;
using CarShowroom.Models;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    /// <summary>Fallback when culture.json is missing.</summary>
    internal static class EntertainmentCultureDefaults
    {
        public static CultureBundle Bundle { get; } = new()
        {
            Proverbs = new List<EntertainmentProverbItem>
            {
                new() { Text = "صبر تلخ است، ولی عاقبتش شیرین", Meaning = "در فروش، پیگیری مداوم جواب می‌دهد." },
                new() { Text = "قطره قطره جمع گردد، وانگهی دریا شود", Meaning = "فروش‌های کوچک، نمایشگاه را می‌سازند." },
                new() { Text = "کار امروز را به فردا میفکن", Meaning = "پیگیری مشتری را به تعویق نینداز." },
                new() { Text = "با مشتری مثل مهمان باش", Meaning = "احترام در مذاکره، اعتماد می‌سازد." },
                new() { Text = "قیمت درست، مشتری درست", Meaning = "قیمت‌گذاری منصف، سرعت فروش را بالا می‌برد." },
            },
            Poems = new List<EntertainmentPoemItem>
            {
                new() { Poet = "فردوسی", Text = "توانا بود هر که دانا بود — ز دانش دل پیر برنا بود" },
                new() { Poet = "سعدی", Text = "بنی آدم اعضای یکدیگرند — که در آفرینش ز یک گوهرند" },
                new() { Poet = "مولانا", Text = "هر که را دل پاک شد — آبش آتش نگردد" },
                new() { Poet = "حافظ", Text = "بیا که غم مخور — زین لحظه فردا نشود" },
                new() { Poet = "پروین اعتصامی", Text = "ز کار نیک برخیز و نیکی کن" },
            },
            Riddles = new List<EntertainmentRiddleItem>
            {
                new() { Question = "چیست چهار چرخ دارد و هر روز در نمایشگاه می‌بینی؟", Answer = "خودرو" },
                new() { Question = "هر ماه عوض می‌شود، روی شیشه می‌ماند؟", Answer = "برگه بیمه" },
                new() { Question = "با آن ماشین را می‌فروشی، بدون آن مشتری مردد می‌شود؟", Answer = "قیمت / کارشناسی" },
                new() { Question = "هر روز صدا دارد، تصویر ندارد؟", Answer = "رادیو" },
                new() { Question = "سفید است، روی ماشین — شهر را یادت می‌اند؟", Answer = "پلاک" },
            },
            Stories = new List<EntertainmentStoryItem>
            {
                new() { Title = "فروش در ۴۸ ساعت", Body = "یک پژو ۲۰۶ با قیمت منصف و عکس‌های تمیز، بعد از یک تماس پیگیری و تست ران، در دو روز فروش رفت.", AgentName = "کارشناس فروش" },
                new() { Title = "مشتری برگشتی", Body = "مشتریی که ۳ ماه قبل «نه» گفته بود، با تغییر قیمت جزئی دوباره آمد و خرید کرد.", AgentName = "مدیر نمایشگاه" },
                new() { Title = "کارشناسی شفاف", Body = "با برگه کارشناسی معتبر، مذاکره ۲۰ دقیقه طول کشید نه ۳ روز.", AgentName = "مدیر نمایشگاه" },
            }
        };
    }
}
