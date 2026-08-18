using System.Collections.Generic;
using System.Linq;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    public static class EntertainmentLanguageCatalog
    {
        public static LanguageHubViewModel BuildHub()
        {
            return new LanguageHubViewModel
            {
                Courses = new List<LanguageCourseInfo>
                {
                    new()
                    {
                        Code = "en",
                        Title = "انگلیسی",
                        Subtitle = "English for showroom",
                        Flag = "🇬🇧",
                        LessonCount = EnglishLessons.Count,
                        ExerciseCount = EnglishLessons.Sum(l => l.Exercises.Count)
                    },
                    new()
                    {
                        Code = "de",
                        Title = "آلمانی",
                        Subtitle = "Deutsch für Autohaus",
                        Flag = "🇩🇪",
                        LessonCount = GermanLessons.Count,
                        ExerciseCount = GermanLessons.Sum(l => l.Exercises.Count)
                    }
                }
            };
        }

        public static LanguageLessonPack? GetLesson(string lang, int index)
        {
            var list = lang?.ToLowerInvariant() switch
            {
                "en" => EnglishLessons,
                "de" => GermanLessons,
                _ => null
            };
            if (list == null || list.Count == 0) return null;
            index = ((index % list.Count) + list.Count) % list.Count;
            var lesson = list[index];
            return new LanguageLessonPack
            {
                Lang = lang!.ToLowerInvariant(),
                Index = index,
                Total = list.Count,
                Title = lesson.Title,
                TitleFa = lesson.TitleFa,
                Exercises = lesson.Exercises
            };
        }

        public static List<LanguageLessonDef> EnglishLessons { get; } = new()
        {
            L("Greetings", "سلام و احوال‌پرسی", new[]
            {
                Mc("سلام به معنی؟", "Hello", "Goodbye", "Thanks", "Sorry", 0),
                Mc("«Thank you» یعنی؟", "متشکرم", "لطفاً", "ببخشید", "خداحافظ", 0),
                Type("ترجمه کنید: لطفاً", "please"),
                Mc("«How are you?» یعنی؟", "حال شما چطور است؟", "اسم شما چیست؟", "کجا هستید؟", "چند سال دارید؟", 0),
                Match(new[] { "Hello", "Goodbye", "Please", "Thanks" }, new[] { "سلام", "خداحافظ", "لطفاً", "متشکرم" }),
                Type("ترجمه کنید: بله", "yes"),
                Mc("«Nice to meet you» یعنی؟", "از ملاقات شما خوشوقتم", "خداحافظ", "ببخشید", "کمک می‌خواهید؟", 0),
            }),
            L("Numbers", "اعداد و قیمت", new[]
            {
                Mc("«One» یعنی؟", "یک", "دو", "ده", "صد", 0),
                Mc("«Ten» یعنی؟", "ده", "پنج", "بیست", "هزار", 0),
                Type("بنویسید: ۵۰ به انگلیسی", "fifty"),
                Mc("«Hundred» یعنی؟", "صد", "هزار", "میلیون", "ده", 0),
                Type("بنویسید: price", "قیمت"),
                Mc("«How much is it?» یعنی؟", "قیمتش چند است؟", "کجاست؟", "چه رنگی است؟", "مدل چیست؟", 0),
                Match(new[] { "cheap", "expensive", "discount", "cash" }, new[] { "ارزان", "گران", "تخفیف", "نقد" }),
            }),
            L("Car basics", "اصطلاحات خودرو", new[]
            {
                Mc("«Car» یعنی؟", "خودرو", "موتور", "چرخ", "بنزین", 0),
                Type("ترجمه کنید: موتور", "engine"),
                Mc("«Mileage» نزدیک به؟", "کارکرد", "رنگ", "قیمت", "پلاک", 0),
                Match(new[] { "brand", "model", "color", "year" }, new[] { "برند", "مدل", "رنگ", "سال" }),
                Mc("«Test drive» یعنی؟", "تست رانندگی", "بیمه", "کارشناسی", "قسط", 0),
                Type("ترجمه کنید: بیمه", "insurance"),
                Mc("«Used car» یعنی؟", "خودروی کارکرده", "خودروی نو", "موتورسیکلت", "کامیون", 0),
            }),
            L("Showroom talk", "مکالمه نمایشگاه", new[]
            {
                Mc("«Can I help you?» یعنی؟", "می‌توانم کمکتان کنم؟", "خداحافظ", "قیمت چند؟", "کجا هستید؟", 0),
                Type("ترجمه کنید: مشتری", "customer"),
                Mc("«We have financing» یعنی؟", "شرایط قسط داریم", "فقط نقد", "بیمه نداریم", "موجود نیست", 0),
                Match(new[] { "offer", "deal", "warranty", "delivery" }, new[] { "پیشنهاد", "معامله", "گارانتی", "تحویل" }),
                Mc("«What is your budget?» یعنی؟", "بودجه‌تان چقدر است؟", "اسمتان چیست؟", "کجا زندگی می‌کنید؟", "رنگ مورد علاقه؟", 0),
                Type("ترجمه کنید: قرارداد", "contract"),
                Mc("«Sold» یعنی؟", "فروخته شد", "موجود", "رزرو", "تعمیر", 0),
            }),
            L("Colors & features", "رنگ و امکانات", new[]
            {
                Mc("«White» یعنی؟", "سفید", "مشکی", "قرمز", "آبی", 0),
                Type("ترجمه کنید: مشکی", "black"),
                Match(new[] { "red", "blue", "silver", "gray" }, new[] { "قرمز", "آبی", "نقره‌ای", "خاکستری" }),
                Mc("«Automatic» یعنی؟", "اتوماتیک", "دستی", "برقی", "گازسوز", 0),
                Type("ترجمه کنید: کولر", "air conditioning"),
                Mc("«Sunroof» یعنی؟", "سانروف", "آینه", "چراغ", "صندوق", 0),
                Mc("«Leather seats» یعنی؟", "صندلی چرمی", "لاستیک نو", "رادیو", "ترمز ABS", 0),
            }),
            L("Daily phrases", "عبارات روزمره", new[]
            {
                Mc("«See you tomorrow» یعنی؟", "فردا می‌بینمت", "امروز بیا", "دیروز آمدم", "هفته بعد", 0),
                Type("ترجمه کنید: فردا", "tomorrow"),
                Match(new[] { "today", "yesterday", "week", "month" }, new[] { "امروز", "دیروز", "هفته", "ماه" }),
                Mc("«I understand» یعنی؟", "متوجه شدم", "نمی‌دانم", "موافقم", "مخالفم", 0),
                Type("ترجمه کنید: کمک", "help"),
                Mc("«No problem» یعنی؟", "مشکلی نیست", "مشکل بزرگ", "ممنوع", "تمام شد", 0),
                Mc("«Welcome» یعنی؟", "خوش آمدید", "خداحافظ", "ببخشید", "متشکرم", 0),
            }),
        };

        public static List<LanguageLessonDef> GermanLessons { get; } = new()
        {
            L("Begrüßung", "سلام و احوال‌پرسی", new[]
            {
                Mc("«Hallo» یعنی؟", "سلام", "خداحافظ", "متشکرم", "لطفاً", 0),
                Mc("«Danke» یعنی؟", "متشکرم", "لطفاً", "ببخشید", "بله", 0),
                Type("ترجمه کنید: لطفاً (آلمانی)", "bitte"),
                Mc("«Wie geht's?» یعنی؟", "حالت چطوره؟", "اسمت چیست؟", "کجایی؟", "چند سالی؟", 0),
                Match(new[] { "Hallo", "Tschüss", "Bitte", "Danke" }, new[] { "سلام", "خداحافظ", "لطفاً", "متشکرم" }),
                Type("ترجمه کنید: بله (آلمانی)", "ja"),
                Mc("«Guten Tag» یعنی؟", "روز بخیر", "شب بخیر", "صبح بخیر", "خداحافظ", 0),
            }),
            L("Zahlen", "اعداد و قیمت", new[]
            {
                Mc("«Eins» یعنی؟", "یک", "دو", "ده", "صد", 0),
                Mc("«Zehn» یعنی؟", "ده", "پنج", "بیست", "هزار", 0),
                Type("بنویسید: قیمت به آلمانی", "preis"),
                Mc("«Hundert» یعنی؟", "صد", "هزار", "میلیون", "ده", 0),
                Match(new[] { "billig", "teuer", "Rabatt", "Bar" }, new[] { "ارزان", "گران", "تخفیف", "نقد" }),
                Mc("«Was kostet das?» یعنی؟", "قیمتش چند است؟", "کجاست؟", "چه رنگی؟", "مدل چیست؟", 0),
                Type("ترجمه کنید: ارزان (آلمانی)", "billig"),
            }),
            L("Auto-Wörter", "اصطلاحات خودرو", new[]
            {
                Mc("«Auto» یعنی؟", "خودرو", "موتور", "چرخ", "بنزین", 0),
                Type("ترجمه کنید: موتور (آلمانی)", "motor"),
                Mc("«Kilometerstand» نزدیک به؟", "کارکرد", "رنگ", "قیمت", "پلاک", 0),
                Match(new[] { "Marke", "Modell", "Farbe", "Jahr" }, new[] { "برند", "مدل", "رنگ", "سال" }),
                Mc("«Probefahrt» یعنی؟", "تست رانندگی", "بیمه", "کارشناسی", "قسط", 0),
                Type("ترجمه کنید: بیمه (آلمانی)", "versicherung"),
                Mc("«Gebrauchtwagen» یعنی؟", "خودروی کارکرده", "خودروی نو", "موتورسیکلت", "کامیون", 0),
            }),
            L("Im Autohaus", "مکالمه نمایشگاه", new[]
            {
                Mc("«Kann ich Ihnen helfen?» یعنی؟", "می‌توانم کمکتان کنم؟", "خداحافظ", "قیمت چند؟", "کجا هستید؟", 0),
                Type("ترجمه کنید: مشتری (آلمانی)", "kunde"),
                Mc("«Wir haben Finanzierung» یعنی؟", "شرایط قسط داریم", "فقط نقد", "بیمه نداریم", "موجود نیست", 0),
                Match(new[] { "Angebot", "Geschäft", "Garantie", "Lieferung" }, new[] { "پیشنهاد", "معامله", "گارانتی", "تحویل" }),
                Mc("«Was ist Ihr Budget?» یعنی؟", "بودجه‌تان چقدر است؟", "اسمتان چیست؟", "کجا زندگی می‌کنید؟", "رنگ مورد علاقه؟", 0),
                Type("ترجمه کنید: قرارداد (آلمانی)", "vertrag"),
                Mc("«Verkauft» یعنی؟", "فروخته شد", "موجود", "رزرو", "تعمیر", 0),
            }),
            L("Farben", "رنگ و امکانات", new[]
            {
                Mc("«Weiß» یعنی؟", "سفید", "مشکی", "قرمز", "آبی", 0),
                Type("ترجمه کنید: مشکی (آلمانی)", "schwarz"),
                Match(new[] { "rot", "blau", "silber", "grau" }, new[] { "قرمز", "آبی", "نقره‌ای", "خاکستری" }),
                Mc("«Automatik» یعنی؟", "اتوماتیک", "دستی", "برقی", "گازسوز", 0),
                Type("ترجمه کنید: کولر (آلمانی)", "klimaanlage"),
                Mc("«Schiebedach» یعنی؟", "سانروف", "آینه", "چراغ", "صندوق", 0),
                Mc("«Ledersitze» یعنی؟", "صندلی چرمی", "لاستیک نو", "رادیو", "ترمز ABS", 0),
            }),
            L("Alltag", "عبارات روزمره", new[]
            {
                Mc("«Bis morgen» یعنی؟", "تا فردا", "امروز", "دیروز", "هفته بعد", 0),
                Type("ترجمه کنید: فردا (آلمانی)", "morgen"),
                Match(new[] { "heute", "gestern", "Woche", "Monat" }, new[] { "امروز", "دیروز", "هفته", "ماه" }),
                Mc("«Ich verstehe» یعنی؟", "متوجه شدم", "نمی‌دانم", "موافقم", "مخالفم", 0),
                Type("ترجمه کنید: کمک (آلمانی)", "hilfe"),
                Mc("«Kein Problem» یعنی؟", "مشکلی نیست", "مشکل بزرگ", "ممنوع", "تمام شد", 0),
                Mc("«Willkommen» یعنی؟", "خوش آمدید", "خداحافظ", "ببخشید", "متشکرم", 0),
            }),
        };

        private static LanguageLessonDef L(string title, string titleFa, LanguageExercise[] exercises)
            => new() { Title = title, TitleFa = titleFa, Exercises = exercises.ToList() };

        private static LanguageExercise Mc(string prompt, string a, string b, string c, string d, int correct)
            => new()
            {
                Type = "mc",
                Prompt = prompt,
                Options = new List<string> { a, b, c, d },
                CorrectIndex = correct,
                Answer = a
            };

        private static LanguageExercise Type(string prompt, string answer)
            => new()
            {
                Type = "type",
                Prompt = prompt,
                Answer = answer,
                Options = new List<string>()
            };

        private static LanguageExercise Match(string[] left, string[] right)
            => new()
            {
                Type = "match",
                Prompt = "موارد مرتبط را جفت کنید",
                Left = left.ToList(),
                Right = right.ToList(),
                Answer = string.Join("|", left.Zip(right, (l, r) => l + "=" + r))
            };
    }

    public class LanguageHubViewModel
    {
        public List<LanguageCourseInfo> Courses { get; set; } = new();
    }

    public class LanguageCourseInfo
    {
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string Flag { get; set; } = string.Empty;
        public int LessonCount { get; set; }
        public int ExerciseCount { get; set; }
    }

    public class LanguageLessonDef
    {
        public string Title { get; set; } = string.Empty;
        public string TitleFa { get; set; } = string.Empty;
        public List<LanguageExercise> Exercises { get; set; } = new();
    }

    public class LanguageLessonPack
    {
        public string Lang { get; set; } = string.Empty;
        public int Index { get; set; }
        public int Total { get; set; }
        public string Title { get; set; } = string.Empty;
        public string TitleFa { get; set; } = string.Empty;
        public List<LanguageExercise> Exercises { get; set; } = new();
    }

    public class LanguageExercise
    {
        public string Type { get; set; } = "mc";
        public string Prompt { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public int CorrectIndex { get; set; }
        public List<string> Options { get; set; } = new();
        public List<string> Left { get; set; } = new();
        public List<string> Right { get; set; } = new();
    }
}
