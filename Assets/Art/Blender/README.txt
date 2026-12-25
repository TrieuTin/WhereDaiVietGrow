Where Kingdoms Grow — Lang Co Viet Nam (Phase 4 Blender Asset Drop-In Guide)
=============================================================================
Full frozen specification: Docs/BLENDER_ASSET_SPEC.md

1. Global Blender Export Settings:
   - Metric units (1m = 1 Unity unit), Origin/Pivot at bottom center (0, 0, 0).
   - Front facing -Y in Blender (+Z Forward in Unity), Apply All Transforms (Ctrl+A).
   - Supported drop-in formats: .fbx, .glb, .gltf, .prefab.

2. Folder & Exact Filename Conventions:
   - Buildings/   : BLD_<BuildingType>_Stage2.fbx  (optional: _Stage0, _Stage1; BLD_<BuildingType> = Stage2)
                    25 types: Campfire, ThatchHut, TileHouse, WoodcutterCamp, ForagerHut, FishingDock,
                    Storehouse, FirewoodYard, VillageWell, RicePaddy, Sawmill, StoneQuarry, RiceMill,
                    BambooPalisade, CommunalHouse, VillageKitchen, TeaHouse, Watchtower, Blacksmith,
                    TailorWorkshop, VillageMarket, WoodenBridge, VillageGate, BuffaloBarn, RiverTradeDock.
   - Characters/  : CHR_Villager_Male, CHR_Villager_Female, CHR_Buffalo, CHR_Wolf, CHR_Bandit
   - Environment/ : ENV_TimberTree, ENV_BambooGrove, ENV_BerryBush, ENV_StoneBoulder, ENV_IronVein
   - Props/       : PRP_TradeBoat, PRP_RiverLantern
   - Textures/    : Shared URP palette textures (e.g., T_LangCo_Palette.png).

3. Optional Empty Sockets (auto-wired by Unity):
   - Socket_Lantern, Socket_Smoke, RiceStalks (or CropLayer), Socket_Carry, Socket_Weapon, Socket_Cargo.

4. Auto-Bind & Audit in Unity Editor:
   - Menu: Where Kingdoms Grow -> Bind Blender Assets (.fbx -> VisualRegistry)
   - Menu: Where Kingdoms Grow -> Audit VisualRegistry Assets
