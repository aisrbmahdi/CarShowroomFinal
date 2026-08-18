using System.Collections.Generic;
using CarShowroom.Models;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    /// <summary>Static catalog of Iranian radio/TV stream pages used by Entertainment.</summary>
    public static class IranMediaCatalog
    {
        public const string TelewebionWebBase = IranMediaChannel.TelewebionWebBase;

        private static readonly string[] TelewebionCdns = { "cdnw", "ncdn", "sdm", "sdw" };
        private static readonly string[] TelewebionCdnTlds = { "com", "ir" };
        private static readonly string[] IransedaHosts = { "s1.cdn1", "s2.cdn2", "s3.cdn2", "s4.cdn3" };
        private static readonly string[] IribCloudHosts = { "s1-cloud.irib.ir", "s2-cloud.irib.ir" };

        private static readonly Dictionary<string, string> IransedaRadio = new()
        {
            ["radioiran"] = "radio-iran",
            ["radiotehran"] = "radio-tehran",
            ["radiopayam"] = "radio-payam",
            ["radiojavan"] = "radio-javan",
            ["radiofarhang"] = "radio-farhang",
            ["radionamayesh"] = "radio-namayesh",
            ["radiosaba"] = "radio-saba",
            ["radiogoftogo"] = "radio-goftogo",
            ["radioeghtesad"] = "radio-eghtesad",
            ["radiovarzesh"] = "radio-varzesh",
            ["radiosalamat"] = "radio-salamat",
            ["radioava"] = "radio-ava",
        };

        /// <summary>slug → مسیر securelive3 (مثلاً tv1hd/tv1hd.m3u8)</summary>
        private static readonly Dictionary<string, string> IribCloudTv = new()
        {
            ["tv1"] = "tv1hd/tv1hd.m3u8",
            ["tv2"] = "tv2hd/tv2hd.m3u8",
            ["tv3"] = "tv3hd/tv3hd.m3u8",
            ["tv4"] = "tv4sd/tv4sd.m3u8",
            ["tehran"] = "tv5sd/tv5sd.m3u8",
            ["irinn"] = "irinnhd/irinnhd.m3u8",
            ["amouzesh"] = "amoozeshsd/amoozeshsd.m3u8",
            ["mostanad"] = "mostanadhd/mostanadhd.m3u8",
            ["namayesh"] = "namayeshhd/namayeshhd.m3u8",
            ["ofogh"] = "ofoghhd/ofoghhd.m3u8",
            ["varzesh"] = "varzeshhd/varzeshhd.m3u8",
            ["pooya"] = "pooyahd/pooyahd.m3u8",
            ["salamat"] = "salamatsd/salamatsd.m3u8",
            ["nasim"] = "nasimhd/nasimhd.m3u8",
            ["omid"] = "omidsd/omidsd.m3u8",
            ["hdtest"] = "tamashahd/tamashahd.m3u8",
            ["ifilm"] = "ifilmhd/ifilmhd.m3u8",
        };

        private static IranMediaChannel Ch(string name, string slug, string? note = null, bool isRadio = false)
        {
            return new IranMediaChannel
            {
                Name = name,
                Slug = slug,
                Note = note,
                StreamUrls = BuildStreamUrls(slug, isRadio)
            };
        }

        public static List<string> BuildStreamUrls(string slug, bool isRadio)
        {
            var urls = new List<string>();

            if (isRadio && IransedaRadio.TryGetValue(slug, out var iranSeda))
            {
                foreach (var host in IransedaHosts)
                    urls.Add($"http://{host}.iranseda.ir:1935/liveedge/{iranSeda}/playlist.m3u8");
            }

            if (!isRadio && IribCloudTv.TryGetValue(slug, out var iribPath))
            {
                foreach (var host in IribCloudHosts)
                    urls.Add($"https://{host}/securelive3/{iribPath}");
            }

            foreach (var tld in TelewebionCdnTlds)
            {
                foreach (var cdn in TelewebionCdns)
                {
                    urls.Add($"https://{cdn}.telewebion.{tld}/{slug}/live/playlist.m3u8");
                    urls.Add($"https://{cdn}.telewebion.{tld}/live/{slug}/playlist.m3u8");
                }
            }

            return urls;
        }

        public static EntertainmentMediaViewModel GetRadioPage()
        {
            return new EntertainmentMediaViewModel
            {
                PageTitle = "رادیو ایران",
                PageIcon = "bi-broadcast-pin",
                IsVideo = false,
                Groups = new List<IranMediaGroup>
                {
                    new()
                    {
                        Title = "رادیوهای سراسری",
                        Icon = "bi-radio",
                        Channels = new List<IranMediaChannel>
                        {
                            Ch("رادیو ایران", "radioiran", "موسیقی و برنامه ملی", true),
                            Ch("رادیو تهران", "radiotehran", null, true),
                            Ch("رادیو پیام", "radiopayam", "اخبار", true),
                            Ch("رادیو جوان", "radiojavan", null, true),
                            Ch("رادیو فرهنگ", "radiofarhang", null, true),
                            Ch("رادیو نمایش", "radionamayesh", null, true),
                            Ch("رادیو صبا", "radiosaba", "موسیقی", true),
                        }
                    },
                    new()
                    {
                        Title = "اخبار، گفتگو و اقتصاد",
                        Icon = "bi-newspaper",
                        Channels = new List<IranMediaChannel>
                        {
                            Ch("رادیو گفتگو", "radiogoftogo", null, true),
                            Ch("رادیو اقتصاد", "radioeghtesad", null, true),
                            Ch("رادیو ورزش", "radiovarzesh", null, true),
                            Ch("رادیو سلامت", "radiosalamat", null, true),
                        }
                    },
                    new()
                    {
                        Title = "موسیقی",
                        Icon = "bi-music-note-beamed",
                        Channels = new List<IranMediaChannel>
                        {
                            Ch("رادیو آوا", "radioava", "موسیقی", true),
                        }
                    }
                }
            };
        }

        public static EntertainmentMediaViewModel GetTvPage()
        {
            return new EntertainmentMediaViewModel
            {
                PageTitle = "تلویزیون ایران",
                PageIcon = "bi-tv",
                IsVideo = true,
                Groups = new List<IranMediaGroup>
                {
                    new()
                    {
                        Title = "کانال‌های خبری",
                        Icon = "bi-newspaper",
                        Channels = new List<IranMediaChannel>
                        {
                            Ch("شبکه خبر", "irinn"),
                            Ch("شبکه ۱", "tv1", "اخبار و مستند"),
                            Ch("شبکه ۲", "tv2"),
                            Ch("شبکه ۴", "tv4"),
                            Ch("افق", "ofogh"),
                        }
                    },
                    new()
                    {
                        Title = "شبکه‌های سراسری",
                        Icon = "bi-collection-play",
                        Channels = new List<IranMediaChannel>
                        {
                            Ch("شبکه ۳", "tv3", "ورزش و سرگرمی"),
                            Ch("شبکه تهران", "tehran", "شبکه ۵"),
                            Ch("ورزش", "varzesh"),
                            Ch("نسیم", "nasim"),
                            Ch("تماشا", "hdtest"),
                            Ch("پویا", "pooya"),
                            Ch("نمایش", "namayesh"),
                            Ch("مستند", "mostanad"),
                            Ch("آموزش", "amouzesh"),
                            Ch("سلامت", "salamat"),
                            Ch("امید", "omid"),
                            Ch("شما", "shoma"),
                            Ch("iFilm", "ifilm"),
                            Ch("ایران کالا", "irankala"),
                            Ch("سپهر", "sepehr"),
                        }
                    },
                    new()
                    {
                        Title = "شبکه‌های استانی",
                        Icon = "bi-geo-alt",
                        Channels = new List<IranMediaChannel>
                        {
                            Ch("اصفهان", "esfahan"),
                            Ch("فارس", "fars"),
                            Ch("خراسان رضوی", "khorasanrazavi"),
                            Ch("خوزستان", "khoozestan"),
                            Ch("آذربایجان غربی", "azarbayjangharbi"),
                            Ch("البرز", "alborz"),
                            Ch("بوشهر", "bushehr"),
                            Ch("خراسان شمالی (اترک)", "atrak"),
                            Ch("خلیج فارس", "khalijefars"),
                            Ch("گیلان (باران)", "baran"),
                            Ch("مازندران (دنا)", "dena"),
                            Ch("کرمان", "kerman"),
                            Ch("کرمانشاه (زاگرس)", "zagros"),
                            Ch("کردستان", "kordestan"),
                            Ch("لرستان (افلاک)", "aflak"),
                            Ch("یزد (تابان)", "taban"),
                            Ch("همدان (سینا)", "sina"),
                            Ch("قزوین", "qazvin"),
                            Ch("سمنان", "semnan"),
                            Ch("ایلام", "ilam"),
                            Ch("چهارمحال (سبز)", "sabz"),
                            Ch("اردبیل (سبلان)", "sabalan"),
                            Ch("آذربایجان شرقی (سهند)", "sahand"),
                            Ch("سیستان (هامون)", "hamoon"),
                            Ch("گلستان (نور)", "noor"),
                            Ch("هرمزگان (کیش)", "kish"),
                            Ch("آبادان", "abadan"),
                            Ch("مهاباد", "mahabad"),
                            Ch("تبرستان", "tabarestan"),
                            Ch("آفتاب", "aftab"),
                            Ch("خاوران", "khavaran"),
                            Ch("اشراق (قم)", "eshragh"),
                            Ch("جهانبین", "jahanbin"),
                        }
                    }
                }
            };
        }
    }
}
