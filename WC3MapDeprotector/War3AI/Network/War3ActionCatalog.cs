namespace WC3MapDeprotector.War3AI.Network
{
    /// <summary>
    /// Catalog of standard Warcraft III FourCC codes, resource costs, and order IDs to resolve raw packet bytes
    /// into human-readable unit, building, and upgrade names with gold and lumber/crystal costs.
    /// </summary>
    public static class War3ActionCatalog
    {
        public enum ObjectCategory
        {
            Unknown,
            Unit,
            Building,
            BuildingUpgrade,
            Research,
            Hero,
            HeroAbility,
            Item
        }

        private static readonly Dictionary<string, (string Name, ObjectCategory Category, int Gold, int Lumber)> _knownFourCC =
            new(StringComparer.Ordinal)
            {
                // === Human Buildings & Upgrades ===
                { "htow", ("Scout Tower", ObjectCategory.Building, 30, 20) },
                { "hgtw", ("Guard Tower", ObjectCategory.BuildingUpgrade, 70, 50) },
                { "hctw", ("Cannon Tower", ObjectCategory.BuildingUpgrade, 120, 100) },
                { "hatw", ("Arcane Tower", ObjectCategory.BuildingUpgrade, 70, 50) },
                { "htown", ("Town Hall", ObjectCategory.Building, 385, 205) },
                { "hkee", ("Keep", ObjectCategory.BuildingUpgrade, 320, 210) },
                { "hcas", ("Castle", ObjectCategory.BuildingUpgrade, 360, 210) },
                { "hbar", ("Human Barracks", ObjectCategory.Building, 160, 60) },
                { "hhou", ("Farm", ObjectCategory.Building, 80, 20) },
                { "hbla", ("Blacksmith", ObjectCategory.Building, 140, 40) },
                { "hlum", ("Lumber Mill", ObjectCategory.Building, 120, 0) },
                { "harm", ("Workshop", ObjectCategory.Building, 140, 140) },
                { "hars", ("Arcane Sanctum", ObjectCategory.Building, 150, 140) },
                { "hgry", ("Gryphon Aviary", ObjectCategory.Building, 140, 150) },
                { "halt", ("Altar of Kings", ObjectCategory.Building, 180, 50) },
                { "hvlt", ("Arcane Vault", ObjectCategory.Building, 130, 30) },

                // === Human Units ===
                { "hpea", ("Peasant", ObjectCategory.Unit, 75, 0) },
                { "hfoo", ("Footman", ObjectCategory.Unit, 135, 0) },
                { "hrif", ("Rifleman", ObjectCategory.Unit, 205, 30) },
                { "hkni", ("Knight", ObjectCategory.Unit, 245, 60) },
                { "hmpr", ("Priest", ObjectCategory.Unit, 135, 10) },
                { "hsor", ("Sorceress", ObjectCategory.Unit, 155, 20) },
                { "hmts", ("Mortar Team", ObjectCategory.Unit, 180, 70) },
                { "hgyr", ("Flying Machine", ObjectCategory.Unit, 90, 30) },
                { "hmtt", ("Siege Engine", ObjectCategory.Unit, 195, 60) },
                { "hdhw", ("Dragonhawk Rider", ObjectCategory.Unit, 200, 30) },
                { "hmil", ("Militia", ObjectCategory.Unit, 0, 0) },

                // === Human Heroes ===
                { "Hamg", ("Archmage", ObjectCategory.Hero, 425, 100) },
                { "Hblm", ("Blood Mage", ObjectCategory.Hero, 425, 100) },
                { "Hmkg", ("Mountain King", ObjectCategory.Hero, 425, 100) },
                { "Hpal", ("Paladin", ObjectCategory.Hero, 425, 100) },

                // === Orc Buildings & Upgrades ===
                { "ogre", ("Great Hall", ObjectCategory.Building, 385, 205) },
                { "ostr", ("Stronghold", ObjectCategory.BuildingUpgrade, 320, 210) },
                { "ofrt", ("Fortress", ObjectCategory.BuildingUpgrade, 360, 210) },
                { "obar", ("Orc Barracks", ObjectCategory.Building, 160, 60) },
                { "owdt", ("Watch Tower", ObjectCategory.Building, 110, 80) },
                { "ofor", ("War Mill", ObjectCategory.Building, 180, 0) },
                { "otrb", ("Orc Burrow", ObjectCategory.Building, 160, 40) },
                { "obea", ("Beastiary", ObjectCategory.Building, 145, 140) },
                { "osld", ("Spirit Lodge", ObjectCategory.Building, 150, 150) },
                { "otau", ("Tauren Totem", ObjectCategory.Building, 135, 155) },
                { "oalt", ("Altar of Storms", ObjectCategory.Building, 180, 50) },
                { "ovln", ("Voodoo Lounge", ObjectCategory.Building, 130, 30) },

                // === Orc Units ===
                { "opeo", ("Peon", ObjectCategory.Unit, 75, 0) },
                { "ogru", ("Grunt", ObjectCategory.Unit, 200, 0) },
                { "orax", ("Raider", ObjectCategory.Unit, 180, 40) },
                { "oshm", ("Shaman", ObjectCategory.Unit, 130, 20) },
                { "odoc", ("Witch Doctor", ObjectCategory.Unit, 145, 25) },
                { "otbk", ("Troll Batrider", ObjectCategory.Unit, 160, 40) },
                { "owyv", ("Wind Rider / Wyvern", ObjectCategory.Unit, 265, 40) },
                { "otbr", ("Troll Berserker", ObjectCategory.Unit, 135, 20) },
                { "ocat", ("Demolisher", ObjectCategory.Unit, 220, 50) },

                // === Orc Heroes ===
                { "Obla", ("Blademaster", ObjectCategory.Hero, 425, 100) },
                { "Ofar", ("Far Seer", ObjectCategory.Hero, 425, 100) },
                { "Otch", ("Tauren Chieftain", ObjectCategory.Hero, 425, 100) },
                { "Oshd", ("Shadow Hunter", ObjectCategory.Hero, 425, 100) },

                // === Undead Buildings & Upgrades ===
                { "unep", ("Necropolis", ObjectCategory.Building, 255, 130) },
                { "unp1", ("Halls of the Dead", ObjectCategory.BuildingUpgrade, 320, 210) },
                { "unp2", ("Black Citadel", ObjectCategory.BuildingUpgrade, 360, 210) },
                { "uzig", ("Ziggurat", ObjectCategory.Building, 150, 50) },
                { "uzg1", ("Spirit Tower", ObjectCategory.BuildingUpgrade, 145, 40) },
                { "uzg2", ("Nerubian Tower", ObjectCategory.BuildingUpgrade, 100, 20) },
                { "usep", ("Crypt", ObjectCategory.Building, 200, 50) },
                { "ugra", ("Graveyard", ObjectCategory.Building, 215, 0) },
                { "uslh", ("Slaughterhouse", ObjectCategory.Building, 140, 135) },
                { "utod", ("Temple of the Damned", ObjectCategory.Building, 155, 140) },
                { "ubon", ("Boneyard", ObjectCategory.Building, 175, 120) },
                { "usap", ("Sacrificial Pit", ObjectCategory.Building, 75, 150) },
                { "ualt", ("Altar of Damnation", ObjectCategory.Building, 180, 50) },
                { "utom", ("Tomb of Relics", ObjectCategory.Building, 130, 30) },

                // === Undead Units ===
                { "uaco", ("Acolyte", ObjectCategory.Unit, 75, 0) },
                { "ugho", ("Ghoul", ObjectCategory.Unit, 120, 0) },
                { "ucry", ("Crypt Fiend", ObjectCategory.Unit, 215, 40) },
                { "ugar", ("Gargoyle", ObjectCategory.Unit, 185, 30) },
                { "uabo", ("Abomination", ObjectCategory.Unit, 240, 70) },
                { "unec", ("Necromancer", ObjectCategory.Unit, 145, 20) },
                { "uban", ("Banshee", ObjectCategory.Unit, 155, 30) },
                { "umtw", ("Meat Wagon", ObjectCategory.Unit, 230, 50) },
                { "ufro", ("Frost Wyrm", ObjectCategory.Unit, 385, 120) },
                { "uobs", ("Obsidian Statue", ObjectCategory.Unit, 200, 35) },
                { "ubsp", ("Destroyer", ObjectCategory.Unit, 100, 50) },
                { "ushd", ("Shade", ObjectCategory.Unit, 75, 0) },

                // === Undead Heroes ===
                { "Udea", ("Death Knight", ObjectCategory.Hero, 425, 100) },
                { "Udre", ("Dreadlord", ObjectCategory.Hero, 425, 100) },
                { "Ulic", ("Lich", ObjectCategory.Hero, 425, 100) },
                { "Ucrl", ("Crypt Lord", ObjectCategory.Hero, 425, 100) },

                // === Night Elf Buildings & Upgrades ===
                { "etol", ("Tree of Life", ObjectCategory.Building, 340, 185) },
                { "etoa", ("Tree of Ages", ObjectCategory.BuildingUpgrade, 320, 180) },
                { "etoe", ("Tree of Eternity", ObjectCategory.BuildingUpgrade, 340, 180) },
                { "emow", ("Moon Well", ObjectCategory.Building, 180, 40) },
                { "eaow", ("Ancient of War", ObjectCategory.Building, 150, 60) },
                { "eaol", ("Ancient of Lore", ObjectCategory.Building, 155, 145) },
                { "eaom", ("Ancient of Wind", ObjectCategory.Building, 150, 140) },
                { "edob", ("Hunter's Hall", ObjectCategory.Building, 210, 100) },
                { "echr", ("Chimaera Roost", ObjectCategory.Building, 140, 190) },
                { "eate", ("Altar of Elders", ObjectCategory.Building, 180, 50) },

                // === Night Elf Units ===
                { "ewsp", ("Wisp", ObjectCategory.Unit, 60, 0) },
                { "earc", ("Archer", ObjectCategory.Unit, 130, 10) },
                { "ehun", ("Huntress", ObjectCategory.Unit, 195, 20) },
                { "ebal", ("Glaive Thrower", ObjectCategory.Unit, 210, 65) },
                { "edry", ("Dryad", ObjectCategory.Unit, 145, 60) },
                { "edoc", ("Druid of the Claw", ObjectCategory.Unit, 255, 80) },
                { "edot", ("Druid of the Talon", ObjectCategory.Unit, 135, 20) },
                { "emtg", ("Mountain Giant", ObjectCategory.Unit, 425, 100) },
                { "ehip", ("Hippogryph", ObjectCategory.Unit, 160, 20) },
                { "echm", ("Chimaera", ObjectCategory.Unit, 330, 70) },
                { "efdr", ("Faerie Dragon", ObjectCategory.Unit, 155, 25) },

                // === Night Elf Heroes ===
                { "Edem", ("Demon Hunter", ObjectCategory.Hero, 425, 100) },
                { "Ekee", ("Keeper of the Grove", ObjectCategory.Hero, 425, 100) },
                { "Emoo", ("Priestess of the Moon", ObjectCategory.Hero, 425, 100) },
                { "Ewar", ("Warden", ObjectCategory.Hero, 425, 100) },

                // === Neutral / Tavern Heroes ===
                { "Nngs", ("Naga Sea Witch", ObjectCategory.Hero, 425, 100) },
                { "Nplh", ("Pit Lord", ObjectCategory.Hero, 425, 100) },
                { "Nbst", ("Beastmaster", ObjectCategory.Hero, 425, 100) },
                { "Npld", ("Pandaren Brewmaster", ObjectCategory.Hero, 425, 100) },
                { "Ntin", ("Tinker", ObjectCategory.Hero, 425, 100) },
                { "Nfir", ("Firelord", ObjectCategory.Hero, 425, 100) },
                { "Nalc", ("Alchemist", ObjectCategory.Hero, 425, 100) },
                { "Nbrn", ("Dark Ranger", ObjectCategory.Hero, 425, 100) },

                // === Human Tech Researches ===
                { "Rhme", ("Iron Forged Swords", ObjectCategory.Research, 100, 100) },
                { "Rhar", ("Iron Plating", ObjectCategory.Research, 125, 150) },
                { "Rhra", ("Black Powder", ObjectCategory.Research, 100, 100) },
                { "Rhla", ("Studded Leather Armor", ObjectCategory.Research, 125, 150) },
                { "Rhac", ("Masonry", ObjectCategory.Research, 100, 100) },
                { "Rhfl", ("Flare", ObjectCategory.Research, 75, 25) },
                { "Rhst", ("Storm Hammers", ObjectCategory.Research, 100, 75) },
                { "Rhri", ("Long Rifles", ObjectCategory.Research, 75, 125) },
                { "Rhse", ("Magic Sentry", ObjectCategory.Research, 50, 50) },
                { "Rhpm", ("Priest Adept/Master Training", ObjectCategory.Research, 100, 50) },
                { "Rhsm", ("Sorceress Adept/Master Training", ObjectCategory.Research, 100, 50) },

                // === Orc Tech Researches ===
                { "Ropg", ("Pillage", ObjectCategory.Research, 75, 25) },
                { "Robs", ("Berserker Strength", ObjectCategory.Research, 50, 150) },
                { "Rome", ("Melee Weapons", ObjectCategory.Research, 100, 100) },
                { "Roar", ("Unit Armor", ObjectCategory.Research, 125, 150) },
                { "Rora", ("Ranged Weapons", ObjectCategory.Research, 100, 100) },
                { "Roen", ("Ensnare", ObjectCategory.Research, 50, 75) },
                { "Rotr", ("Troll Regeneration", ObjectCategory.Research, 100, 100) },
                { "Rosp", ("Spiked Barricades", ObjectCategory.Research, 25, 75) },
                { "Rosm", ("Shaman Adept/Master Training", ObjectCategory.Research, 100, 50) },
                { "Rowd", ("Witch Doctor Adept/Master Training", ObjectCategory.Research, 100, 50) },

                // === Undead Tech Researches ===
                { "Rume", ("Unholy Strength", ObjectCategory.Research, 100, 100) },
                { "Ruar", ("Unholy Armor", ObjectCategory.Research, 125, 150) },
                { "Rura", ("Creature Attack", ObjectCategory.Research, 100, 100) },
                { "Rucr", ("Creature Carapace", ObjectCategory.Research, 125, 150) },
                { "Rucb", ("Cannibalize", ObjectCategory.Research, 75, 0) },
                { "Rugf", ("Ghoul Frenzy", ObjectCategory.Research, 100, 150) },
                { "Ruwb", ("Web", ObjectCategory.Research, 75, 75) },
                { "Rune", ("Necromancer Adept/Master Training", ObjectCategory.Research, 100, 50) },
                { "Ruba", ("Banshee Adept/Master Training", ObjectCategory.Research, 100, 50) },
                { "Rufb", ("Freezing Breath", ObjectCategory.Research, 150, 225) },
                { "Rusk", ("Skeletal Longevity", ObjectCategory.Research, 50, 75) },

                // === Night Elf Tech Researches ===
                { "Reme", ("Strength of the Moon", ObjectCategory.Research, 100, 100) },
                { "Rear", ("Moon Armor", ObjectCategory.Research, 125, 150) },
                { "Remg", ("Strength of the Wild", ObjectCategory.Research, 100, 100) },
                { "Reir", ("Reinforced Hides", ObjectCategory.Research, 125, 150) },
                { "Rehs", ("Hardened Skin", ObjectCategory.Research, 100, 175) },
                { "Resm", ("Mark of the Claw", ObjectCategory.Research, 100, 100) },
                { "Resi", ("Abolish Magic", ObjectCategory.Research, 75, 50) },
                { "Reec", ("Corrosive Breath", ObjectCategory.Research, 100, 100) },
                { "Redc", ("Druid of the Claw Training", ObjectCategory.Research, 100, 50) },
                { "Redt", ("Druid of the Talon Training", ObjectCategory.Research, 100, 50) }
            };

        private static readonly Dictionary<uint, string> _knownOrders =
            new()
            {
                { 0x000D0003, "smart (Right Click / Context Action)" },
                { 0x000D000F, "move (Move to Point)" },
                { 0x000D000C, "stop (Stop)" },
                { 0x000D0010, "attack (Attack Unit / Point)" },
                { 0x000D0012, "attackground (Attack Ground)" },
                { 0x000D0016, "patrol (Patrol Route)" },
                { 0x000D0019, "holdposition (Hold Position)" },
                { 0x000D0014, "build (Construct Building)" },
                { 0x000D001B, "repair (Repair Structure)" },
                { 0x000D002A, "harvest (Gather Resources)" },
                { 0x000D0037, "humanbarracks (Place Human Barracks)" },
                { 0x000D0038, "humanfarm (Place Farm)" },
                { 0x000D0039, "scouttower (Place Scout Tower)" },
                { 0x000D003A, "townhall (Place Town Hall)" },
                { 0x000D003B, "blacksmith (Place Blacksmith)" },
                { 0x000D003C, "humanlumbermill (Place Lumber Mill)" },
                { 0x000D003D, "altarofkings (Place Altar of Kings)" },
                { 0x000D003E, "workshop (Place Workshop)" },
                { 0x000D003F, "arcanesanctum (Place Arcane Sanctum)" },
                { 0x000D0040, "gryphonaviary (Place Gryphon Aviary)" },
                { 0x000D0041, "arcanevault (Place Arcane Vault)" },
                { 0x000D0042, "greatshall (Place Great Hall)" },
                { 0x000D0043, "orcbarracks (Place Orc Barracks)" },
                { 0x000D0044, "orcwachtower (Place Watch Tower)" },
                { 0x000D0045, "warmill (Place War Mill)" },
                { 0x000D0046, "orcburrow (Place Orc Burrow)" },
                { 0x000D0047, "taurencamp (Place Tauren Totem)" },
                { 0x000D0048, "spiritlodge (Place Spirit Lodge)" },
                { 0x000D0049, "beastiary (Place Beastiary)" },
                { 0x000D004A, "altarofstorms (Place Altar of Storms)" },
                { 0x000D004B, "voodoolounge (Place Voodoo Lounge)" },
                { 0x000D004C, "necropolis (Place Necropolis)" },
                { 0x000D004D, "crypt (Place Crypt)" },
                { 0x000D004E, "graveyard (Place Graveyard)" },
                { 0x000D004F, "ziggurat (Place Ziggurat)" },
                { 0x000D0050, "slaughterhouse (Place Slaughterhouse)" },
                { 0x000D0051, "templeofthecursed (Place Temple of the Damned)" },
                { 0x000D0052, "boneyard (Place Boneyard)" },
                { 0x000D0053, "altarofdamnation (Place Altar of Damnation)" },
                { 0x000D0054, "sacrificialpit (Place Sacrificial Pit)" },
                { 0x000D0055, "tombofrelics (Place Tomb of Relics)" },
                { 0x000D0056, "treeoflife (Place Tree of Life)" },
                { 0x000D0057, "ancientofwar (Place Ancient of War)" },
                { 0x000D0058, "huntershall (Place Hunter's Hall)" },
                { 0x000D0059, "ancientoflore (Place Ancient of Lore)" },
                { 0x000D005A, "ancientofwind (Place Ancient of Wind)" },
                { 0x000D005B, "altarofelders (Place Altar of Elders)" },
                { 0x000D005C, "moonwell (Place Moon Well)" },
                { 0x000D005D, "chimaeraroost (Place Chimaera Roost)" },
                { 0x000D005E, "ancientofwonders (Place Ancient of Wonders)" }
            };

        /// <summary>
        /// Resolves a 4-character FourCC code into a descriptive name and object category.
        /// </summary>
        public static (string Name, ObjectCategory Category) ResolveFourCC(string fourCC)
        {
            if (string.IsNullOrWhiteSpace(fourCC))
            {
                return ("Unknown", ObjectCategory.Unknown);
            }

            if (_knownFourCC.TryGetValue(fourCC, out var info))
            {
                return (info.Name, info.Category);
            }

            return (fourCC, ObjectCategory.Unknown);
        }

        /// <summary>
        /// Retrieves the gold and lumber costs for a known unit, building, or research FourCC code.
        /// </summary>
        public static (int Gold, int Lumber) GetCosts(string fourCC)
        {
            if (!string.IsNullOrWhiteSpace(fourCC) && _knownFourCC.TryGetValue(fourCC, out var info))
            {
                return (info.Gold, info.Lumber);
            }
            return (0, 0);
        }

        /// <summary>
        /// Resolves an in-game action order ID to its command name (e.g. Move, Smart, Place Farm).
        /// </summary>
        public static string ResolveOrderId(uint orderId)
        {
            if (_knownOrders.TryGetValue(orderId, out var name))
            {
                return name;
            }

            var asFourCC = ((int)orderId).ToFourCC();
            if (asFourCC.All(c => c >= 32 && c <= 126))
            {
                var resolved = ResolveFourCC(asFourCC);
                if (resolved.Category != ObjectCategory.Unknown)
                {
                    return $"{resolved.Name} ('{asFourCC}')";
                }
            }

            return $"0x{orderId:X8}";
        }
    }
}
