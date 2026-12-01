using AbyssalLegacy;
using System.Linq;

namespace AbyssalLegacy.Application;

/// <summary>Stable authored identity for each generated settlement, independent of the current simulation state.</summary>
public sealed record SettlementStoryProfile(
    string EnglishTheme,
    string ChineseTheme,
    string EnglishNotice,
    string ChineseNotice,
    string EnglishTrade,
    string ChineseTrade)
{
    public static SettlementStoryProfile ForTown(string id) => id switch
    {
        "town-lumenwatch" => new(
            "A beacon town on the old forest road", "舊林道上的烽火鎮",
            "Lumenwatch grew around its roadside beacon. The hall keeps the lantern lit, while the market serves travelers crossing the woodland frontier.",
            "明烽鎮沿著舊林道的烽火燈發展。村會堂負責守燈，市集則供應往返林地邊境的旅人。",
            "Lantern Market", "燈火市集"),
        "town-reedhaven" => new(
            "A waterside village of ferrymen and reed workers", "渡船人與蘆材工匠的水岸村",
            "Reedhaven follows the quiet waterways. Its landing and workshops support boatmen, fishers, and makers who work the marsh reeds.",
            "蘆灣村沿著平緩水道而建。渡口與工坊支撐著船夫、漁人，以及採蘆編作的匠人。",
            "Reed & Ferry Market", "蘆材渡口市集"),
        "town-ashcross" => new(
            "A highland crossing for charcoal and caravan trade", "炭薪與商隊往來的高地渡鎮",
            "Ashcross grew where upland tracks meet. Charcoal burners and caravan hands bring their goods to the crossing before the road climbs into the hills.",
            "灰燼渡口位於幾條高地小徑的交會處。燒炭人與商隊在道路進入山地前，會先到這裡交換貨物。",
            "Crossing Exchange", "山道交易場"),
        "town-firford" => new(
            "A forest waystation built by timber crews", "伐木工與旅人共用的森林驛站",
            "Firford is a small road station at the forest edge. Its common green is a stopping place for timber crews and travelers before the long woodland path.",
            "杉灣驛是森林邊緣的小型道路驛站。公共綠地讓伐木隊與旅人在進入漫長林道前稍作休息。",
            "Timber Exchange", "木材交換所"),
        "town-willowstead" => new(
            "A farming hamlet beside willow water", "依傍柳溪的農耕聚落",
            "Willowstead is organized around small farms and shared water. The green and well sit between homes, gardens, and the route that carries produce outward.",
            "柳溪莊以小農田與共用水源為中心。公共綠地和水井位於住宅、菜園與運送收成的道路之間。",
            "Harvest Stalls", "收成攤集"),
        "town-stonehearth" => new(
            "A quarry town shaped by stonecutters", "由採石匠建立的石作聚落",
            "Stonehearth grew beside workable highland stone. Its trade quarter gathers cut blocks, tools, and provisions before they travel down the hill roads.",
            "石爐鎮依著可開採的高地石材發展。交易區集散石料、工具與補給，再沿山路送往各處。",
            "Stonecutters' Row", "石匠街"),
        "town-saltreach" => new(
            "A coastal village of fishers and salt makers", "漁人與製鹽人居住的海岸村",
            "Saltreach faces the coast. Fishers and salt makers bring their catch and goods to the market road, where visiting crews can stock up before sailing on.",
            "鹽角村面向海岸。漁人與製鹽人沿著市集道路販售漁獲和貨物，讓停靠的船隊補足物資再出航。",
            "Salt & Net Market", "鹽網市集"),
        _ => new(
            "A settlement shaped by its roads and neighbors", "沿道路與鄰里逐漸形成的聚落",
            "The settlement's notice board records the shared work that keeps its homes, roads, and market supplied.",
            "聚落公告記錄著居民共同維持住宅、道路與市集補給的日常工作。",
            "Market Quarter", "市集區"),
    };

    public static (string English, string Chinese) DistrictName(SettlementDistrict district, SettlementStoryProfile profile) => district switch
    {
        SettlementDistrict.Core => ("Town Green", "鎮中心廣場"),
        SettlementDistrict.Residential => ("Home Quarter", "住宅區"),
        SettlementDistrict.Trade => (profile.EnglishTrade, profile.ChineseTrade),
        SettlementDistrict.Commons => ("Common Green", "公共綠地"),
        _ => ("Town Green", "鎮中心廣場"),
    };

    public static string LocalizeRoles(string roleSummary, bool chinese) => string.Join(chinese ? "、" : ", ",
        roleSummary.Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries)
            .Select(role => (role, english: role switch
            {
                "hall" => "town hall", "inn" => "inn", "shop" => "market shop", "workshop" => "workshop",
                "storehouse" => "storehouse", "shrine" => "shrine", "home" => "homes", _ => role,
            }, zh: role switch
            {
                "hall" => "村會堂", "inn" => "旅店", "shop" => "市集商鋪", "workshop" => "工坊",
                "storehouse" => "貨棧", "shrine" => "祠堂", "home" => "民居", _ => role,
            }))
            .Select(item => chinese ? item.zh : item.english));

    public static (string English, string Chinese) BuildingName(string role, SettlementStoryProfile profile) => role switch
    {
        "hall" => ("Town Hall", "村會堂"),
        "inn" => ("Wayfarers' Inn", "旅人客棧"),
        "shop" => (profile.EnglishTrade, profile.ChineseTrade),
        "workshop" => ("Craft Workshop", "工匠工坊"),
        "storehouse" => ("Merchants' Storehouse", "商隊貨棧"),
        "shrine" => ("Roadside Shrine", "路旁祠堂"),
        _ => ("Village Home", "村民住屋"),
    };
}
