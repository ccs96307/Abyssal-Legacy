using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace AbyssalLegacy;

internal sealed class CreativeTownCatalog
{
    internal const string Art = "res://Assets/Art/CreativeTown/";
    internal const int Cell = CreativeTownTerrain.CellSize;
    public readonly Dictionary<string, CreativeTownAsset> Items = new();
    public readonly Dictionary<int, Rect2I> WaterRegions = new();
    public readonly Dictionary<int, Rect2I> Walls = new();
    public readonly Dictionary<int, Rect2I> Fences = new();
    public readonly Dictionary<int, Rect2I> StoneEdges = new();
    public readonly Dictionary<string, Rect2I> Gates = new();
    public readonly Dictionary<string, Vector2> OutdoorEffectPoints = new();
    private readonly Dictionary<string, Texture2D> _textures = new();

    public CreativeTownCatalog()
    {
        using var building = Read("Building/manifest.json");
        var atlases = building.RootElement.GetProperty("atlases");
        var surfaces = ReadRegions(atlases.GetProperty("surfaces"));
        foreach (var (id, group, en, zh) in new[]
        {
            ("oak_boards_east_west", "Homes", "Oak boards", "橫向橡木板"),
            ("oak_boards_north_south", "Homes", "Oak boards · vertical", "縱向橡木板"),
            ("weathered_boards_east_west", "Homes", "Weathered boards", "橫向舊木板"),
            ("weathered_boards_north_south", "Homes", "Weathered boards · vertical", "縱向舊木板"),
            ("end_grain_floor", "Homes", "End-grain floor", "端木地板"),
            ("limestone_paving", "Roads", "Limestone", "石板"),
            ("dirt_path", "Roads", "Dirt path", "土路"),
            ("sand", "Roads", "Sand", "砂地"),
            ("meadow", "Garden", "Meadow", "草地"),
            ("pebble_grass", "Garden", "Pebble grass", "礫石草地"),
            ("tilled_soil", "Farms", "Tilled soil", "耕土"),
            ("damp_earth", "Farms", "Damp earth", "濕土"),
        })
            Add(id, group, en, zh, "Building/surfaces.png", Vector2I.One, CreativeTownKind.Surface, surfaces[id]);

        foreach (var pair in ReadRegions(atlases.GetProperty("timber_walls"))) Walls[System.Convert.ToInt32(pair.Key[5..], 16)] = pair.Value;
        foreach (var pair in ReadRegions(atlases.GetProperty("rail_fences"))) Fences[System.Convert.ToInt32(pair.Key[5..], 16)] = pair.Value;
        foreach (var pair in ReadRegions(atlases.GetProperty("wood_gates"))) Gates[pair.Key] = pair.Value;
        Add("timber_wall", "Walls", "Timber wall", "木牆", "Building/timber_walls.png", Vector2I.One, region: Walls[10]);
        Add("rail_fence", "Walls", "Rail fence", "木欄", "Building/rail_fences.png", Vector2I.One, region: Fences[10]);
        Add("wood_gate", "Walls", "Wide wooden door", "寬木門", "Building/wood_gates.png", new Vector2I(2, 1), region: Gates["east_west_wide_closed"]);

        using var water = Read("Water/manifest.json");
        foreach (var tile in water.RootElement.GetProperty("tiles").EnumerateArray())
            WaterRegions[tile.GetProperty("mask").GetInt32()] = Region(tile.GetProperty("pixel_rect"));
        Add("water", "Farms", "Dig water", "挖水渠／池塘", "Water/water_autotile.png", Vector2I.One, CreativeTownKind.Surface, WaterRegions[0]);

        Add("sapling", "Garden", "Sapling", "樹苗", "Plants/sapling.png", Vector2I.One);
        Add("young_tree", "Garden", "Young tree", "幼樹", "Plants/young_tree.png", new Vector2I(2, 2));
        Add("mature_tree", "Garden", "Mature tree", "成樹", "Plants/mature_tree.png", new Vector2I(3, 3));
        Add("stump", "Garden", "Stump", "樹樁", "Plants/stump.png", Vector2I.One);

        using var outdoor = Read("Outdoor/manifest.json");
        foreach (var pair in ReadRegions(outdoor.RootElement.GetProperty("stone_masks")))
            StoneEdges[System.Convert.ToInt32(pair.Key[5..], 16)] = pair.Value;
        var props = outdoor.RootElement.GetProperty("sprites").EnumerateArray()
            .ToDictionary(entry => entry.GetProperty("id").GetString()!);
        foreach (var (id, spriteId, group, en, zh) in new[]
        {
            (CreativeTownLayout.WheatCropId, "wheat_2", "Farms", "Wheat", "小麥"),
            (CreativeTownLayout.BeanCropId, "beans_2", "Farms", "Climbing beans", "攀藤豆"),
            ("flowerbed", "flowerbed", "Garden", "Flower bed", "花圃"),
            ("house_sign", "house_sign", "Homes", "House sign", "門牌"),
            ("berry_bush", "berry_bush", "Garden", "Berry bush", "漿果灌木"),
            ("streetlamp", "streetlamp", "Plaza", "Street lamp", "戶外路燈"),
            ("fountain", "fountain", "Plaza", "Fountain", "石造噴泉"),
            ("stone_edge", "stone_edge", "Plaza", "Stone edging", "廣場石邊"),
        })
        {
            var sprite = props[spriteId];
            var size = sprite.GetProperty("footprint_cells");
            Add(id, group, en, zh, "Outdoor/" + sprite.GetProperty("file").GetString(),
                new Vector2I(size[0].GetInt32(), size[1].GetInt32()),
                region: id == "stone_edge" ? StoneEdges[10] : null);
            if (sprite.TryGetProperty("features", out var features))
            {
                string feature = id == "fountain" ? "water_spout_center_px" : "light_glass_center_px";
                if (features.TryGetProperty(feature, out var point))
                    OutdoorEffectPoints.Add(id, new Vector2(point[0].GetSingle(), point[1].GetSingle()));
            }
        }

        foreach (var (id, en, zh, wide, depth) in new[]
        {
            ("bed", "Bed", "木床", 1, 2), ("bench", "Bench", "長凳", 2, 1),
            ("table", "Dining table", "餐桌", 2, 1), ("chair", "Chair", "椅子", 1, 1),
            ("chest", "Chest", "收納箱", 1, 1), ("bookshelf", "Bookshelf", "書架", 2, 1),
            ("cabinet", "Cabinet", "矮櫃", 1, 1), ("workbench", "Workbench", "工作檯", 2, 1),
            ("hearth", "Hearth", "壁爐", 2, 1), ("rug", "Rug", "地毯", 2, 2),
            ("lantern", "Lantern", "提燈", 1, 1), ("potted_plant", "Potted plant", "盆栽", 1, 1),
        })
        {
            string path = $"Furniture/{id}.png";
            if (ResourceLoader.Exists(Art + path))
                Add(id, "Interiors", en, zh, path, new Vector2I(wide, depth));
        }

        foreach (var (id, en, zh, wide, depth) in new[]
        {
            ("smith_forge", "Smith's forge", "鐵匠爐", 2, 1),
            ("smith_anvil", "Anvil", "鐵砧", 1, 1),
            ("smith_tool_rack", "Smith's tool rack", "鐵匠工具架", 2, 1),
            ("farmer_grain_bin", "Grain bin", "穀物箱", 2, 1),
            ("farmer_seed_table", "Seed table", "種子桌", 2, 1),
            ("farmer_drying_rack", "Drying rack", "曬架", 2, 1),
            ("apothecary_bench", "Apothecary bench", "藥劑工作桌", 2, 1),
            ("apothecary_cabinet", "Apothecary cabinet", "藥劑櫃", 1, 1),
            ("apothecary_herb_stand", "Herb stand", "草藥架", 1, 1),
            ("cook_range", "Cook's range", "廚爐", 2, 1),
            ("cook_prep_table", "Preparation table", "備料桌", 2, 1),
            ("cook_dish_rack", "Dish rack", "碗盤架", 2, 1),
            ("mason_bench", "Mason's bench", "石匠工作桌", 2, 1),
            ("mason_stone_bin", "Stone bin", "石料箱", 1, 1),
            ("mason_tool_stand", "Mason's tool stand", "石匠工具架", 1, 1),
            ("cartographer_desk", "Cartographer's desk", "繪圖師書桌", 2, 1),
            ("cartographer_map_cabinet", "Map cabinet", "地圖櫃", 1, 1),
            ("cartographer_chart_stand", "Chart stand", "航海圖架", 1, 1),
        })
        {
            string path = $"Professions/{id}.png";
            Add(id, "Professions", en, zh, path, new Vector2I(wide, depth));
        }
    }

    public Texture2D CropTexture(string id, int stage)
    {
        string species = id == CreativeTownLayout.WheatCropId ? "wheat" : "beans";
        return Texture(Art + $"Outdoor/Crops/{species}_{stage}.png");
    }

    public Texture2D Texture(string path)
    {
        if (!_textures.TryGetValue(path, out var texture))
            _textures[path] = texture = GD.Load<Texture2D>(path);
        return texture;
    }

    private void Add(string id, string group, string en, string zh, string path, Vector2I size,
        CreativeTownKind kind = CreativeTownKind.Fixture, Rect2I? region = null)
    {
        Items.Add(id, new CreativeTownAsset
        {
            Id = id, Category = group, NameEn = en, NameZh = zh,
            TexturePath = Art + path, Size = size, Kind = kind, Region = region,
        });
    }

    private static JsonDocument Read(string path) => JsonDocument.Parse(FileAccess.GetFileAsString(Art + path));

    private static Dictionary<string, Rect2I> ReadRegions(JsonElement list)
    {
        var result = new Dictionary<string, Rect2I>();
        foreach (var item in list.EnumerateArray())
            result.Add(item.GetProperty("id").GetString()!, Region(item.GetProperty("region")));
        return result;
    }

    private static Rect2I Region(JsonElement array) => new(array[0].GetInt32(), array[1].GetInt32(),
        array[2].GetInt32(), array[3].GetInt32());
}
