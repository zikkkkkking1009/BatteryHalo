using System;
using System.Text.RegularExpressions;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // 名称清洗 / 品牌与硬件类综合分类（不因未知名称误丢真实外设）
        // ==================================================================
        public static string CleanName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string name = Regex.Replace(raw, @"\s+", " ").Trim();
            name = Regex.Replace(name, @"\s*\((2\.4\s*G(Hz)?|BT|Bluetooth)\)", "", RegexOptions.IgnoreCase).Trim();
            name = Regex.Replace(name, @"\s+(Hands-Free|Stereo|Audio|Avrcp|AG)\s*$", "", RegexOptions.IgnoreCase).Trim();
            return name;
        }

        internal static bool IsLikelyNonPeripheral(string name)
        {
            string n = (name ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(n)) return false;

            string[] tokens =
            {
                "iphone", "ipad", "macbook", "imac", "desktop-", "laptop-", "surface", "thinkpad",
                "galaxy s", "galaxy z", "galaxy tab", "pixel ", "redmi ", "xiaomi ", "mi ",
                "huawei p", "huawei mate", "matepad", "oppo find", "vivo ", "honor ", "oneplus ",
                "smart tv", "bravia", "tesla", "carplay", "bmw", "mercedes", "audi"
            };

            foreach (string t in tokens)
            {
                if (n.Contains(t)) return true;
            }
            return false;
        }

        internal static bool ResolveBluetoothKind(
            string name,
            bool hasKeyboardClass,
            bool hasMouseClass,
            bool hasAudioClass,
            bool hasGamepadClass,
            bool hasHidClass,
            bool hasBatteryProp,
            out string type,
            out string category)
        {
            // 1. 关键词命中直接得出精准分类
            Classify(name, out type, out category);
            if (type != "other") return true;

            // 2. 品牌无关：按 Windows PnP 硬件类识别
            if (hasGamepadClass)
            {
                type = "gamepad";
                category = "游戏手柄";
                return true;
            }
            if (hasKeyboardClass)
            {
                type = "keyboard";
                category = "无线键盘";
                return true;
            }
            if (hasMouseClass)
            {
                type = "mouse";
                category = "无线鼠标";
                return true;
            }
            if (hasAudioClass)
            {
                type = "headphone";
                category = "无线耳机";
                return true;
            }

            // 3. 无明确外设硬件类时，排除明显非外设（手机/电脑/电视/车机）
            if (IsLikelyNonPeripheral(name)) return false;

            // 4. 只要属于 HID 类或报告了系统电量属性，一律保留显示
            if (hasHidClass || hasBatteryProp)
            {
                type = "other";
                category = "蓝牙外设";
                return true;
            }

            return false;
        }

        internal static void Classify(string name, out string type, out string category)
        {
            string n = (name ?? "").ToLowerInvariant();

            if (n.Contains("keyboard") || n.Contains("键盘") || n.Contains("azoth") || n.Contains("falchion") ||
                n.Contains("scope") || n.Contains("aula") || n.Contains("f87") || n.Contains("f75") || n.Contains("f99") ||
                n.Contains("keychron") || n.Contains("nuphy") || n.Contains("ducky") || n.Contains("g915") || n.Contains("mx keys") ||
                n.Contains("hhkb") || n.Contains("filco") || n.Contains("lofree") || n.Contains("leopold") ||
                n.Contains("varmilo") || n.Contains("realforce") || n.Contains("akko") || n.Contains("niz") ||
                n.Contains("rk61") || n.Contains("rk84") || n.Contains("anne pro") || n.Contains("wooting") ||
                n.Contains("magic keyboard") || n.Contains("k380") || n.Contains("k780") ||
                n.Contains("blackwidow") || n.Contains("deathstalker") || n.Contains("huntsman") || n.Contains("joro") ||
                n.Contains("melgeek") || n.Contains("iqunix") || n.Contains("epomaker") || n.Contains("ajazz") ||
                n.Contains("leobog") || n.Contains("rainy75") || n.Contains("hi75") || n.Contains("crush80") ||
                n.Contains("drunkdeer") || n.Contains("monsgeek") || n.Contains("vgn s99") || n.Contains("k98"))
            {
                type = "keyboard";
                category = "无线键盘";
                return;
            }

            if (n.Contains("mouse") || n.Contains("鼠标") || n.Contains("keris") || n.Contains("harpe") ||
                n.Contains("gladius") || n.Contains("pugio") || n.Contains("chakram") || n.Contains("spatha") ||
                n.Contains("viper") || n.Contains("deathadder") || n.Contains("basilisk") || n.Contains("g502") ||
                n.Contains("mx master") || n.Contains("aerox") || n.Contains("pulsar") || n.Contains("scyrox") ||
                n.Contains("gpw") || n.Contains("superlight") || n.Contains("g304") || n.Contains("g305") ||
                n.Contains("orochi") || n.Contains("magic mouse") || n.Contains("magic trackpad") ||
                n.Contains("trackpad") || n.Contains("wacom") || n.Contains("m720") || n.Contains("anywhere") ||
                n.Contains("lamzu") || n.Contains("finalmouse") || n.Contains("zowie") || n.Contains("vgn") || n.Contains("rapoo") ||
                n.Contains("cobra") || n.Contains("naga") || n.Contains("pro click") || n.Contains("atheris") ||
                n.Contains("mamba") || n.Contains("lancehead") || n.Contains("hyperpolling") ||
                n.Contains("vxe") || n.Contains("darmoshark") || n.Contains("wlmouse") || n.Contains("zaopin") ||
                n.Contains("ninjutso") || n.Contains("glorious") || n.Contains("endgame") || n.Contains("vaxee") ||
                n.Contains("dareu") || n.Contains("mchose a") || n.Contains("mchose l") || n.Contains("mchose k") ||
                n.Contains("mchose m") || n.Contains("atk x1") || n.Contains("atk f1") || n.Contains("atk z1") ||
                n.Contains("atk u2") || n.Contains("atk r1") || n.Contains("dragonfly") || n.Contains("prime wireless") ||
                n.Contains("rival 3") || n.Contains("rival 650") || n.Contains("m65") || n.Contains("katar") || n.Contains("harpo"))
            {
                type = "mouse";
                category = "无线鼠标";
                return;
            }

            if (n.Contains("headset") || n.Contains("headphone") || n.Contains("earphone") || n.Contains("earbuds") ||
                n.Contains("pelta") || n.Contains("bowie") || n.Contains("edifier") || n.Contains("airpods") ||
                n.Contains("freebuds") || n.Contains("buds") || n.Contains("wh-") || n.Contains("wf-") ||
                n.Contains("bose") || n.Contains("jbl") || n.Contains("耳机") || n.Contains("耳麦") ||
                n.Contains("sennheiser") || n.Contains("momentum") || n.Contains("marshall") || n.Contains("beats") ||
                n.Contains("soundcore") || n.Contains("moondrop") || n.Contains("qcy") || n.Contains("enco") ||
                n.Contains("freeclip") || n.Contains("nothing ear") || n.Contains("pixel buds") || n.Contains("galaxy buds") ||
                n.Contains("linkbuds") || n.Contains("qc35") || n.Contains("qc45") || n.Contains("xm3") ||
                n.Contains("xm4") || n.Contains("xm5") || n.Contains("cloud") || n.Contains("arctis") ||
                n.Contains("barracuda") || n.Contains("blackshark") || n.Contains("kraken") || n.Contains("hs80") ||
                n.Contains("hs70") || n.Contains("void") || n.Contains("virtuoso") || n.Contains("astro") ||
                n.Contains("inzone") || n.Contains("pulse 3d") || n.Contains("pulse elite") || n.Contains("audeze") ||
                n.Contains("maxwell") || n.Contains("epos") || n.Contains("gsp") || n.Contains("jabra") ||
                n.Contains("shokz") || n.Contains("openrun") || n.Contains("openfit") || n.Contains("audio-technica") ||
                n.Contains("ath-") || n.Contains("beoplay") || n.Contains("bowers") || n.Contains("px7") || n.Contains("px8") ||
                n.Contains("neptune") || n.Contains("mchose v9") || n.Contains("mchose x9") || n.Contains("mchose s9") ||
                n.Contains("g533") || n.Contains("g535") || n.Contains("g733") || n.Contains("g933") || n.Contains("g935") ||
                n.Contains("g pro x") || n.Contains("atk n9") || n.Contains("delta ii") || n.Contains("cetra"))
            {
                type = "headphone";
                category = "无线耳机";
                return;
            }

            if (n.Contains("controller") || n.Contains("gamepad") || n.Contains("手柄") || n.Contains("xbox") ||
                n.Contains("dualsense") || n.Contains("dualshock") || n.Contains("8bitdo") ||
                n.Contains("flydigi") || n.Contains("beitong") || n.Contains("gulikit") ||
                n.Contains("switch pro") || n.Contains("joy-con") || n.Contains("pro controller") ||
                n.Contains("gamesir") || n.Contains("bigbig won") || n.Contains("mobapad") ||
                n.Contains("vader") || n.Contains("apex ") || n.Contains("kk3") || n.Contains("cyclone"))
            {
                type = "gamepad";
                category = "游戏手柄";
                return;
            }

            type = "other";
            category = "无线外设";
        }
    }
}
