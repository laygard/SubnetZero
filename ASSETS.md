# Assets

Source and license of every file that is not code.

| File | Author | Source | License |
|---|---|---|---|
| `mods/base/assets/**` | SubnetZero | made for this project with `tools/assets` | CC0 |
| `tools/assets/human.npz` | MakeHuman: Data Collection AB, Joel Palmius, Jonas Hauquier | https://github.com/makehumancommunity/mpfb2, commit `30c159e4632ce72a6c0c6ec9650987cf432608cc`, details below | CC0 |
| `tools/assets/motion.npz` | Mesh2Motion | https://github.com/Mesh2Motion/mesh2motion-app, commit `342da14956893dab0d2a4687588c2ce09f423e01`, details below | CC0 |
| `mods/base/maps/*.json`, `mods/base/decor/*.json` | SubnetZero | made for this project | CC0 |
| `src/Game/title.jpg`, `src/Game/logo.png` | SubnetZero | made for this project, rendered from our own models. The letters of the logo are drawn with the font Anton (OFL) | CC0 |
| `src/Game/effects/*.png` | Unity Technologies, Kenney, adapted by SubnetZero | see "Fire and smoke" | CC0 |
| `src/Game/anton.ttf` | The Anton Project Authors | https://github.com/google/fonts/tree/main/ofl/anton, license in `src/Game/anton-OFL.txt` | SIL Open Font License 1.1 |
| `mods/base/assets/vehicles/plates_*.ktx2`, `plates.json` | SubnetZero, letters and digits: Gutenberg Labo | drawn by `tools/assets/number_plates.py`. The signs come from the fonts GL-Nummernschild-Mtl and GL-Nummernschild-Eng, https://github.com/Gutenberg-Labo/GL-Nummernschild. The seal is an own drawing without a real coat of arms, all numbers are invented | Fonts: "Unlimited permission is granted to use, copy, and distribute it, with or without modification, either commercially and noncommercially." Rest: CC0 |
| `mods/fun/assets/**` | SubnetZero | made for this project with `tools/assets` | CC0 |
| `mods/examples/*/assets/**`, `mods/examples/example_map/maps/*.json` | SubnetZero | made for this project with `tools/assets` | CC0 |

Models, textures and animations come from the scripts in `tools/assets` (Blender and Python), no external sources were used, except for the pictures of fire and smoke, the photographed surfaces, the sky and the small scanned things from Poly Haven, the bodies and the movement of the figures, the shots of the firearms, the steps, the breaking glass and most other sounds, see below. This includes the maps `power_plant.glb`, `freibad.glb`, `karawanserei.glb`, `fischerdorf.glb`, `wadi.glb`, `pegelturm.glb`, `borgo.glb`, `freight_yard.glb`, `skigebiet.glb`, `flugzeughalle.glb` and `uboot.glb` with their signs, markings and leaves (scripts of the same names, `decals.py`, `scars.py`): the layouts are own designs, all symbols are generic and drawn by the script, no font is used. (The number plates of the vehicles are not part of the maps, see above.) The two patches on the clothes of the figures (a fox and a tower) are own inventions as well, drawn by `emblems.py`. The chick and the feather come from `props_animals.py`, the three hens from an AI-made model, see "Models made by AI". `gloves.py` calculates the gloves completely, shape and pictures: they contain no photo and no other model. Special weapons, what falls out of weapons and the sounds of the mod "fun" are calculated, by `tools/assets/weapon_sounds.py` and `sounds.py`. These contain no recordings. Fonts of the menus come from the operating system.

## Photographed surfaces, plants and things

All from [Poly Haven](https://polyhaven.com), CC0 ([license](https://polyhaven.com/license)), except for the damaged roads. They were recolored, reduced and compressed with the scripts named here.

| Files | Source | Script |
|---|---|---|
| `mods/base/assets/textures/*_photo_*` (surfaces) | [clay_plaster](https://polyhaven.com/a/clay_plaster), [clay_block_wall](https://polyhaven.com/a/clay_block_wall), [dry_ground_rocks](https://polyhaven.com/a/dry_ground_rocks), [rough_linen](https://polyhaven.com/a/rough_linen), [asphalt_01](https://polyhaven.com/a/asphalt_01), [blue_metal_plate](https://polyhaven.com/a/blue_metal_plate), [clay_roof_tiles](https://polyhaven.com/a/clay_roof_tiles), [cliff_side](https://polyhaven.com/a/cliff_side), [concrete_tiles](https://polyhaven.com/a/concrete_tiles), [concrete_wall_007](https://polyhaven.com/a/concrete_wall_007), [concrete_wall_009](https://polyhaven.com/a/concrete_wall_009), [damaged_concrete_floor](https://polyhaven.com/a/damaged_concrete_floor), [dense_sand](https://polyhaven.com/a/dense_sand), [factory_wall](https://polyhaven.com/a/factory_wall), [grass_ground](https://polyhaven.com/a/grass_ground), [gravel_stones](https://polyhaven.com/a/gravel_stones), [hangar_concrete_floor](https://polyhaven.com/a/hangar_concrete_floor), [medieval_blocks_03](https://polyhaven.com/a/medieval_blocks_03), [painted_plaster_wall](https://polyhaven.com/a/painted_plaster_wall), [raw_plank_wall](https://polyhaven.com/a/raw_plank_wall), [red_brick](https://polyhaven.com/a/red_brick), [rustic_stone_wall](https://polyhaven.com/a/rustic_stone_wall), [sandy_gravel](https://polyhaven.com/a/sandy_gravel), [square_cobblestone](https://polyhaven.com/a/square_cobblestone), [stone_pathway](https://polyhaven.com/a/stone_pathway), [worn_asphalt](https://polyhaven.com/a/worn_asphalt), bark of [pine_tree_01](https://polyhaven.com/a/pine_tree_01) | `photo_textures.py` |
| `mods/base/assets/textures/snow*` | [snow_02](https://polyhaven.com/a/snow_02), [asphalt_snow](https://polyhaven.com/a/asphalt_snow), [snow_field_aerial](https://polyhaven.com/a/snow_field_aerial) | `photo_textures.py` |
| `mods/base/assets/textures/wear_photo_*` | the same pictures | `photo_wear.py` |
| `mods/base/assets/textures/road_*` | [AsphaltDamageSet001](https://ambientcg.com/a/AsphaltDamageSet001) from ambientCG, CC0 ([license](https://docs.ambientcg.com/license/)) | `photo_overlays.py` |
| `mods/base/assets/textures/{enamel,bright,deck_plate,lino,veneer}_*` | [DiamondPlate001](https://ambientcg.com/a/DiamondPlate001), [Metal009](https://ambientcg.com/a/Metal009), [Metal012](https://ambientcg.com/a/Metal012), [PaintedMetal004](https://ambientcg.com/a/PaintedMetal004), [Rubber004](https://ambientcg.com/a/Rubber004), [Wood066](https://ambientcg.com/a/Wood066) from ambientCG, CC0 ([license](https://docs.ambientcg.com/license/)) | `boat_textures.py` |
| `mods/base/assets/textures/sky_clouds.ktx2` | [kloofendal_48d_partly_cloudy_puresky](https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky) | `photo_sky.py` |
| `mods/base/assets/textures/leaves_fine_*.ktx2` | [shrub_01](https://polyhaven.com/a/shrub_01), [shrub_03](https://polyhaven.com/a/shrub_03), [shrub_04](https://polyhaven.com/a/shrub_04), [jacaranda_tree](https://polyhaven.com/a/jacaranda_tree) | `photo_twigs.py` |
| `mods/base/assets/textures/leaves_winter_*.ktx2` | [fir_tree_01](https://polyhaven.com/a/fir_tree_01), the snow is drawn | `photo_winter.py` |
| the boulders in `mods/base/assets/maps/skigebiet.glb` (shape only, `tools/assets/shapes/boulder.npz`) | [namaqualand_boulder_04](https://polyhaven.com/a/namaqualand_boulder_04) | `scan_shape.py` |
| `mods/base/assets/textures/far_trees_*.ktx2` | [island_tree_01](https://polyhaven.com/a/island_tree_01), [island_tree_02](https://polyhaven.com/a/island_tree_02), [pine_tree_01](https://polyhaven.com/a/pine_tree_01), rendered from eight sides; the cypress is our own model | `photo_far_trees.py`, `cypress.py` |
| `mods/base/assets/textures/lawn_albedo.ktx2` | [grass_bermuda_01](https://polyhaven.com/a/grass_bermuda_01), [grass_medium_02](https://polyhaven.com/a/grass_medium_02) | `photo_lawn.py` |
| `mods/base/assets/textures/boards_*.ktx2` | [brown_planks_09](https://polyhaven.com/a/brown_planks_09), the paint on them is calculated | `photo_boards.py` |
| `mods/base/assets/details/*.glb` | [shrub_03](https://polyhaven.com/a/shrub_03), [dandelion_01](https://polyhaven.com/a/dandelion_01), [nettle_plant](https://polyhaven.com/a/nettle_plant), [utility_box_01](https://polyhaven.com/a/utility_box_01), [concrete_road_barrier](https://polyhaven.com/a/concrete_road_barrier) | `photo_objects.py` |
| `mods/base/assets/props/barrel.glb`, `canister.glb`, `carton.glb`, `carton_stack.glb`, `tires.glb`, `basket.glb`, `flower_pot.glb`, `toolbox.glb` | [barrel_03](https://polyhaven.com/a/barrel_03), [cardboard_box_01](https://polyhaven.com/a/cardboard_box_01), [old_tyre](https://polyhaven.com/a/old_tyre), [wicker_basket_02](https://polyhaven.com/a/wicker_basket_02), [metal_jerrycan_green](https://polyhaven.com/a/metal_jerrycan_green), [metal_toolbox](https://polyhaven.com/a/metal_toolbox), [planter_pot_clay](https://polyhaven.com/a/planter_pot_clay), [periwinkle_plant](https://polyhaven.com/a/periwinkle_plant) | `photo_objects.py` |
| `mods/base/assets/details/site_fence.glb` | pictures of [granular_concrete](https://polyhaven.com/a/granular_concrete), [rusty_metal_sheet](https://polyhaven.com/a/rusty_metal_sheet), [rough_linen](https://polyhaven.com/a/rough_linen) | `site_fence.py` |
| `mods/base/assets/details/fruit_bowls.glb`, the apples in `props/crate_fruit.glb` | [food_apple_01](https://polyhaven.com/a/food_apple_01), [food_pomegranate_01](https://polyhaven.com/a/food_pomegranate_01), [food_lime_01](https://polyhaven.com/a/food_lime_01), [food_pears_asian_01](https://polyhaven.com/a/food_pears_asian_01), [lemon](https://polyhaven.com/a/lemon); the oranges are the lemon in another color and shape, the bowls are own work | `photo_fruit.py` |
| `mods/base/assets/props/bottle.glb`, `desk.glb`, `chair.glb`, `table_small.glb`, `cactus.glb`, `oil_can.glb`, `swim_ring.glb`, `trap_mouse.glb`, `plant.glb`, `plant_tall.glb`, the clay of `jar_large.glb` and `jar_small.glb` | [wine_bottles_01](https://polyhaven.com/a/wine_bottles_01), [metal_office_desk](https://polyhaven.com/a/metal_office_desk), [SchoolChair_01](https://polyhaven.com/a/SchoolChair_01), [round_wooden_table_01](https://polyhaven.com/a/round_wooden_table_01), [potted_plant_04](https://polyhaven.com/a/potted_plant_04), [small_oil_can_01](https://polyhaven.com/a/small_oil_can_01), [lifebuoy](https://polyhaven.com/a/lifebuoy), [mousetrap](https://polyhaven.com/a/mousetrap), [pachira_aquatica_01](https://polyhaven.com/a/pachira_aquatica_01), [food_apple_01](https://polyhaven.com/a/food_apple_01), [planter_pot_clay](https://polyhaven.com/a/planter_pot_clay) | `photo_things.py` |
| `mods/base/assets/weapons/machete*`, `axe*`, `crowbar*` | [machete](https://polyhaven.com/a/machete), [wooden_axe_03](https://polyhaven.com/a/wooden_axe_03), [crowbar_01](https://polyhaven.com/a/crowbar_01) | `photo_melee.py` |
| `mods/base/assets/props/crate.glb`, `crate_small.glb`, `crate_fruit.glb`, `crate_fish.glb`, `sack.glb`, `stool.glb`, `wood_stool.glb`, `low_table.glb`, `towels.glb`, `lounger.glb`, `beach_chair.glb` (own shapes, photographed wood and cloth) | [raw_plank_wall](https://polyhaven.com/a/raw_plank_wall), [rough_linen](https://polyhaven.com/a/rough_linen), [hessian_230](https://polyhaven.com/a/hessian_230), [terry_cloth](https://polyhaven.com/a/terry_cloth) | `props.py --photos` |
| `mods/base/assets/props/`: `basket_flat.glb`, `basket_lid.glb`, `bench_painted.glb`, `bookcase.glb`, `books_pile.glb`, `books_row.glb`, `bread_basket.glb`, `breakfast.glb`, `broom.glb`, `cabinet_painted.glb`, `candelabrum.glb`, `candle_brass.glb`, `candle_wood.glb`, `carafe.glb`, `cement_bag.glb`, `chair_gothic.glb`, `chair_painted.glb`, `cheese_box.glb`, `chest_wood.glb`, `clipboard.glb`, `clock_bell.glb`, `clock_wall.glb`, `commode.glb`, `copper_jug.glb`, `copper_pan.glb`, `copper_pot.glb`, `copper_vase.glb`, `crate_army.glb`, `crate_plastic.glb`, `extinguisher_stand.glb`, `fire_alarm.glb`, `goblet.glb`, `hand_truck.glb`, `ladder.glb`, `lantern_oil.glb`, `lantern_wood.glb`, `metal_shelf.glb`, `milk_can.glb`, `milk_jug.glb`, `office_desk_metal.glb`, `oil_lamp.glb`, `pail_wood.glb`, `painting.glb`, `spade.glb`, `spinning_wheel.glb`, `statue.glb`, `stool_bar.glb`, `stool_rustic.glb`, `table_long.glb`, `table_wood.glb`, `tea_set.glb`, `tins.glb`, `tool_cart.glb`, `tool_chest.glb`, `tub_wood.glb`, `vase_blue.glb`, `vase_white.glb`, `vice.glb`, `wine_barrel.glb`, `wine_red.glb`, `wine_row.glb`, `wine_white.glb`, `wood_bowl.glb`; `mods/base/assets/rooms/`: `chandelier_iron.glb`, `lamp_caged.glb`, `lamp_hanging.glb`, `lamp_wall.glb` | [antique_ceramic_vase_01](https://polyhaven.com/a/antique_ceramic_vase_01), [bench_vice_01](https://polyhaven.com/a/bench_vice_01), [book_encyclopedia_set_01](https://polyhaven.com/a/book_encyclopedia_set_01), [brass_candleholders](https://polyhaven.com/a/brass_candleholders), [brass_goblets](https://polyhaven.com/a/brass_goblets), [brass_pan_01](https://polyhaven.com/a/brass_pan_01), [brass_pot_01](https://polyhaven.com/a/brass_pot_01), [brass_vase_02](https://polyhaven.com/a/brass_vase_02), [brass_vase_03](https://polyhaven.com/a/brass_vase_03), [caged_hanging_light](https://polyhaven.com/a/caged_hanging_light), [cement_bag](https://polyhaven.com/a/cement_bag), [ceramic_vase_01](https://polyhaven.com/a/ceramic_vase_01), [ceramic_vase_02](https://polyhaven.com/a/ceramic_vase_02), [CheeseBox_01](https://polyhaven.com/a/CheeseBox_01), [clipboard](https://polyhaven.com/a/clipboard), [croissant](https://polyhaven.com/a/croissant), [fancy_picture_frame_01](https://polyhaven.com/a/fancy_picture_frame_01), [fire_alarm](https://polyhaven.com/a/fire_alarm), [gothic_statue](https://polyhaven.com/a/gothic_statue), [GothicCommode_01](https://polyhaven.com/a/GothicCommode_01), [hand_truck](https://polyhaven.com/a/hand_truck), [hanging_industrial_lamp](https://polyhaven.com/a/hanging_industrial_lamp), [industrial_wall_lamp](https://polyhaven.com/a/industrial_wall_lamp), [jug_01](https://polyhaven.com/a/jug_01), [korean_fire_extinguisher_01](https://polyhaven.com/a/korean_fire_extinguisher_01), [Lantern_01](https://polyhaven.com/a/Lantern_01), [lantern_chandelier_01](https://polyhaven.com/a/lantern_chandelier_01), [long_life_food](https://polyhaven.com/a/long_life_food), [metal_jug](https://polyhaven.com/a/metal_jug), [metal_office_desk](https://polyhaven.com/a/metal_office_desk), [metal_stool_01](https://polyhaven.com/a/metal_stool_01), [metal_tool_chest](https://polyhaven.com/a/metal_tool_chest), [old_military_crate](https://polyhaven.com/a/old_military_crate), [painted_wooden_bench](https://polyhaven.com/a/painted_wooden_bench), [painted_wooden_cabinet](https://polyhaven.com/a/painted_wooden_cabinet), [painted_wooden_chair_02](https://polyhaven.com/a/painted_wooden_chair_02), [plastic_crate_02](https://polyhaven.com/a/plastic_crate_02), [rusted_spade_01](https://polyhaven.com/a/rusted_spade_01), [spinning_wheel_01](https://polyhaven.com/a/spinning_wheel_01), [tea_set_01](https://polyhaven.com/a/tea_set_01), [tool_cart](https://polyhaven.com/a/tool_cart), [vintage_oil_lamp](https://polyhaven.com/a/vintage_oil_lamp), [vintage_telephone_wall_clock](https://polyhaven.com/a/vintage_telephone_wall_clock), [wall_clock](https://polyhaven.com/a/wall_clock), [wicker_basket_01](https://polyhaven.com/a/wicker_basket_01), [wicker_basket_02](https://polyhaven.com/a/wicker_basket_02), [wine_barrel_01](https://polyhaven.com/a/wine_barrel_01), [wine_bottles_01](https://polyhaven.com/a/wine_bottles_01), [wooden_bookshelf_worn](https://polyhaven.com/a/wooden_bookshelf_worn), [wooden_bowl_01](https://polyhaven.com/a/wooden_bowl_01), [wooden_broom](https://polyhaven.com/a/wooden_broom), [wooden_bucket_01](https://polyhaven.com/a/wooden_bucket_01), [wooden_bucket_02](https://polyhaven.com/a/wooden_bucket_02), [wooden_candlestick](https://polyhaven.com/a/wooden_candlestick), [wooden_crate_01](https://polyhaven.com/a/wooden_crate_01), [wooden_cutting_board](https://polyhaven.com/a/wooden_cutting_board), [wooden_ladder](https://polyhaven.com/a/wooden_ladder), [wooden_lantern_01](https://polyhaven.com/a/wooden_lantern_01), [wooden_stool_01](https://polyhaven.com/a/wooden_stool_01), [wooden_table_02](https://polyhaven.com/a/wooden_table_02), [WoodenChair_01](https://polyhaven.com/a/WoodenChair_01), [WoodenTable_01](https://polyhaven.com/a/WoodenTable_01), [worn_metal_rack](https://polyhaven.com/a/worn_metal_rack) | `photo_rooms.py` |
| `mods/base/assets/rooms/`: `carpet_*.glb`, `fabrics.glb`, `loom.glb`, `kitchen.glb`, `church.glb` (own shapes and patterns, some with photographed wood) | [painted_wooden_cabinet](https://polyhaven.com/a/painted_wooden_cabinet), [wooden_crate_01](https://polyhaven.com/a/wooden_crate_01), [wooden_table_02](https://polyhaven.com/a/wooden_table_02) | `room_models.py` |
| `mods/base/assets/props/`: `sofa_leather.glb`, `sofa_old.glb`, `armchair.glb`, `bed_iron.glb`, `stove.glb`, `microwave.glb`, `kettle.glb`, `suitcase.glb`, `chair_plastic.glb`, `picnic_table.glb`, `generator.glb`, `compost.glb`, `planter_wood.glb`, `chalkboard.glb`, `watering_can.glb`, `football.glb`, `street_lantern.glb`, `power_cabinet.glb` | [sofa_02](https://polyhaven.com/a/sofa_02), [sofa_03](https://polyhaven.com/a/sofa_03), [ArmChair_01](https://polyhaven.com/a/ArmChair_01), [old_bed_frame](https://polyhaven.com/a/old_bed_frame), [electric_stove](https://polyhaven.com/a/electric_stove), [vintage_microwave](https://polyhaven.com/a/vintage_microwave), [vintage_electric_kettle](https://polyhaven.com/a/vintage_electric_kettle), [vintage_suitcase](https://polyhaven.com/a/vintage_suitcase), [plastic_monobloc_chair_01](https://polyhaven.com/a/plastic_monobloc_chair_01), [wooden_picnic_table](https://polyhaven.com/a/wooden_picnic_table), [portable_generator](https://polyhaven.com/a/portable_generator), [compost_bags](https://polyhaven.com/a/compost_bags), [planter_box_03](https://polyhaven.com/a/planter_box_03), [standing_chalkboard_01](https://polyhaven.com/a/standing_chalkboard_01), [watering_can_metal_01](https://polyhaven.com/a/watering_can_metal_01), [football](https://polyhaven.com/a/football), [street_lamp_01](https://polyhaven.com/a/street_lamp_01), [utility_box_02](https://polyhaven.com/a/utility_box_02) | `photo_furniture.py` |
| `mods/base/assets/rooms/wall_things.glb` | [exterior_aircon_unit](https://polyhaven.com/a/exterior_aircon_unit), [garden_hose_wall_mounted_01](https://polyhaven.com/a/garden_hose_wall_mounted_01), [industrial_wall_sconce](https://polyhaven.com/a/industrial_wall_sconce), [medical_box](https://polyhaven.com/a/medical_box), [power_box_01](https://polyhaven.com/a/power_box_01), [security_camera_01](https://polyhaven.com/a/security_camera_01), [street_lamp_02](https://polyhaven.com/a/street_lamp_02), [rollershutter_window_01](https://polyhaven.com/a/rollershutter_window_01), [ornate_mirror_01](https://polyhaven.com/a/ornate_mirror_01), [dartboard](https://polyhaven.com/a/dartboard) | `photo_wall.py` |
| `mods/base/assets/rooms/fittings.glb` (own shapes and pictures, some with photographed wood) | [wooden_crate_01](https://polyhaven.com/a/wooden_crate_01) | `wall_models.py` |
| `mods/base/assets/plants/tuft.glb`, `mods/base/assets/plants/straw.glb` | [grass_medium_02](https://polyhaven.com/a/grass_medium_02) | `photo_plants.py` |
| `mods/base/assets/plants/gazania.glb` | [flower_gazania](https://polyhaven.com/a/flower_gazania) | `photo_plants.py` |
| `mods/base/assets/plants/empodium.glb` | [flower_empodium](https://polyhaven.com/a/flower_empodium) | `photo_plants.py` |
| `mods/base/assets/plants/brush.glb` | [shrub_03](https://polyhaven.com/a/shrub_03) | `photo_plants.py` |
| `mods/base/assets/plants/fern.glb` | [fern_02](https://polyhaven.com/a/fern_02) | `photo_plants.py` |
| `mods/base/assets/plants/rooibos.glb` | [wild_rooibos_bush](https://polyhaven.com/a/wild_rooibos_bush) | `photo_plants.py` |
| `mods/base/assets/plants/iceplant.glb` | [crystalline_iceplant](https://polyhaven.com/a/crystalline_iceplant) | `photo_plants.py` |
| `mods/base/assets/plants/stones.glb` | [namaqualand_boulder_04](https://polyhaven.com/a/namaqualand_boulder_04) | `photo_plants.py` |
| `mods/base/assets/plants/palm.glb` (own shapes, no pictures) | none, made for this project | `photo_plants.py` |

Some props are models by [3dmodelscc0](https://3dmodelscc0.itch.io), CC0, read on 2026-12-30. The license stands in the description of each pack. They were made smaller, turned and fitted to the boxes of the game with `photo_objects.py`.

| File | Model and pack | License, exact words |
| --- | --- | --- |
| `mods/base/assets/props/extinguisher.glb`, `mods/base/assets/props/sign_stand.glb`, `mods/base/assets/props/pallet.glb`, `mods/base/assets/details/cement_mixer.glb` | Fire_Extinguisher, CautionSign_WetFloor, Wood_Pallet, Cement_Mixer from [Industrial props pack 2](https://3dmodelscc0.itch.io/free-cc0-3d-industrial-props-pack-2) | "Collection of 9 unique 3D industrial props, all offered under a CC0 public domain license." |
| `mods/base/assets/props/sled.glb` (shape only, `tools/assets/shapes/toboggan.npz`, made smaller, own surfaces) | [Toboggan](https://opengameart.org/content/toboggan) by Teh_Bucket | CC0 1.0 (seen 2026-12-31) |
| `mods/base/assets/props/gas_bottle.glb`, `mods/base/assets/props/cable_drum.glb`, `mods/base/assets/details/pallet_truck.glb` | Gas_Cylinder, CableDrum, PalletTruck from [Industrial 3D models](https://3dmodelscc0.itch.io/free-cc0-industrial-3d-models) | "Collection of 12 unique 3D industrial props, all offered under a CC0 public domain license." |
| `mods/base/assets/props/cone.glb`, `mods/base/assets/details/dumpster.glb` | Traffic_Cone, Dumpster from [City environment pack](https://3dmodelscc0.itch.io/city-environment-pack) | "Collection of 11 unique 3D city environment props, all offered under a CC0 public domain license." |
| `mods/base/assets/props/trash_bin.glb` | Plastic_Trash_Bin from [City environment pack 2](https://3dmodelscc0.itch.io/free-cc0-city-environment-pack-2) | "Collection of 9 unique 3D city environment props, all offered under a CC0 public domain license." |

## Shots of the firearms

Shots, empty clicks and the moving parts while reloading of pistols, submachine guns, rifles, machine guns and shotguns (`mods/base/assets/sounds/weapons/`) are cut from the "Free Firearm Sound Library" by Ben Jaszczak and others, released as CC0 1.0. Used was the mirror https://github.com/buddingmonkey/FreeFirearmsSFXLibrary, commit `beb2f4041f3d6740fa0aeaf0e71159bd65a78c1b`, folder `Master Tracks`. `tools/assets/weapon_recordings.py` lists the used tracks and mixes them. The recordings themselves (9 GB) are not part of this repository.

Pitch, strength and echo are changed, and some weapons are mixed from two recordings. The weapons of the game are invented and do not represent the recorded ones.

## Fanfares

`mods/base/assets/sounds/fanfare_*.ogg` are played by `tools/assets/fanfares.py` on single notes of trumpet, horn, trombone, timpani, snare and cymbals from the [VSCO 2 Community Edition](https://github.com/sgossner/VSCO-2-CE) by Versilian Studios, commit `52ceb8232052f43e60090dbdccc6eff7d0252ac2`, released as CC0 1.0 (`LICENSE` in that repository). `fanfare_stadium` also has "Crowd Cheer II" by FoolBoyMedia (https://freesound.org/s/397435/, CC0 1.0, copy in RezAIT00/rezsfx). `fanfare_retro` is calculated. The tunes are written for the game, except `fanfare_tell`: the overture to "Guillaume Tell" by Gioachino Rossini, 1829, public domain.

## Steps and landings

`mods/base/assets/sounds/alarm.ogg` is cut by `tools/assets/alarm_sound.py` from "G45-02 Short Bursts Sub Alarms" of the tape [45 Submarine Effects](https://archive.org/details/GOLD_TAPE_45_Submarine_Effects) in the USC sound effect archive, released as CC0 1.0.

`mods/base/assets/sounds/step_*.ogg` and `land_*.ogg` are mixed by `tools/assets/step_sounds.py` from recordings by Nox_Sound on Freesound (https://freesound.org/people/Nox_Sound/), released as CC0 1.0: numbers 490951 (hard dirty ground, wading), 530384 (gritty stones), 543685 (wood), 548384 (mud), 556002 (gravel), 556042 (grass), 558472 (rock), 564893 (wet sand), 496420 (leaves) and 613849 (mountain boots in snow), each at `https://freesound.org/s/<number>/`. Used were the single footfalls cut from them in https://github.com/hoffspot/conquest, commit `2d73b28ff1641c5fe14bc90f699077dbe5b1b79a` (snow: `d450a614ab60b1e3724b1d6ebffeaf58708f67dd`), folder `client/sounds`. The ringing of metal, the hollow sound of boards and plastic and the click of tiles are calculated and lie on top of a recording.

## Announcer of the kill streaks

`mods/base/assets/sounds/streak_*.ogg` is a computed voice, no recording and no copy of a real announcer. `tools/assets/announcer.py` lets it speak with [Kokoro 82M](https://huggingface.co/hexgrad/Kokoro-82M) (weights under Apache 2.0, stock voice `am_fenrir`) through [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache 2.0), makes it deeper and adds the hall. Neither the model nor the program is part of the game.

## Sounds of the world, of water, traps, signals and chickens

`tools/assets/recorded_sounds.py` mixes them from recordings that are released as CC0 1.0. Its list `SOURCES` names the file that is loaded for each layer. Pitch, length, strength and frequencies are changed, and most sounds have several layers. On 2026-12-30 the original page of every recording named CC0. For the "Impact Sounds" by Kenney the license file in their archive was read instead.

| Sounds | Author | Original | Copy |
|---|---|---|---|
| `beep` | zerolagtime | https://freesound.org/s/144418/ | Mazzega720/irineu-mod |
| `body_fall_*` | leonelmail | https://freesound.org/s/504626/ | webdevcody/survive-the-night-fps |
| `body_fall_*` | Wigglesworth | https://freesound.org/s/853591/ | jaher/shadow-six |
| `break_cardboard`, `headshot_*`, `hit`, `hurt_*`, `impact_*`, `kill`, `wall_concrete_crack`, `impact_shield_*`, `weapons/shield_shot_*` | Kenney | https://kenney.nl/assets/impact-sounds | RezAIT00/rezsfx |
| `break_cardboard`, `break_plant`, `impact_grass_*` | j1987, DDT197, vibe_crc, sillygrizzlies | https://freesound.org/s/106114/ https://freesound.org/s/445788/ https://freesound.org/s/59315/ https://freesound.org/s/635053/ | webdevcody/survive-the-night-fps |
| `break_cardboard`, `impact_grass_*`, `impact_sand_*` | worthahep88 | https://freesound.org/s/319222/ https://freesound.org/s/319229/ | birkmann/zugriff |
| `break_ceramic`, `break_plastic`, `impact_plastic_*`, `impact_tiles_*`, `menu`, `trap_click`, `trap_spring` | rubberduck | https://opengameart.org/content/100-cc0-sfx | RezAIT00/rezsfx |
| `break_ceramic`, `break_plastic`, `impact_*`, `impact_sand_*`, `impact_tiles_*`, `wall_brick_crack`, `wall_concrete_*`, `wall_concrete_crack`, `wall_sheet_*` | rubberduck | https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx | RezAIT00/rezsfx |
| `break_metal`, `break_wood`, `impact_metal_*`, `impact_plastic_*`, `impact_sheet_*`, `impact_wood_*`, `smoke`, `trap_click`, `trap_snap`, `wall_sheet_*`, `wall_sheet_crack`, `wall_wood_*`, `wall_wood_crack`, `work`, `impact_shield_*`, `weapons/shield_shot_*` | rubberduck | https://opengameart.org/content/100-cc0-metal-and-wood-sfx | RezAIT00/rezsfx |
| `break_plant` | burnsie289, northern87, burbujafilms, kyles | https://freesound.org/s/152413/ https://freesound.org/s/369986/ https://freesound.org/s/392009/ https://freesound.org/s/452570/ | webdevcody/survive-the-night-fps |
| `break_wood`, `wall_wood_*` | Talitha5, egomassive, benjaminpotter, wavecal22 | https://freesound.org/s/262538/ https://freesound.org/s/536777/ https://freesound.org/s/343164/ https://freesound.org/s/537459/ | webdevcody/survive-the-night-fps |
| `buy` | Zott820 | https://freesound.org/s/209578/ | Mazzega720/irineu-mod |
| `chicken_cackle_*` | Rudmer_Rotteveel | https://freesound.org/s/316920/ | RezAIT00/rezsfx |
| `chicken_cackle_*` | josepharaoh99 (now Jofae) | https://freesound.org/s/353252/ | RezAIT00/rezsfx |
| `chicken_cackle_*`, `chicken_cluck_*` | jsbarrett | https://freesound.org/s/200335/ | RezAIT00/rezsfx |
| `chicken_cluck_*` | JarredGibb | https://freesound.org/s/233093/ | RezAIT00/rezsfx |
| `chicken_cluck_*` | musicradiocreative | https://freesound.org/s/197103/ | RezAIT00/rezsfx |
| `chicken_flutter_*` | Adam_N (account deleted) | https://freesound.org/s/330964/ | RezAIT00/rezsfx |
| `chicken_flutter_*` | Adam_N (account deleted) | https://freesound.org/s/330966/ | RezAIT00/rezsfx |
| `chicken_peep_*` | Barbamiz | https://freesound.org/s/116135/ | RezAIT00/rezsfx |
| `choke_*` | bernalchaves | https://freesound.org/s/317654/ | RezAIT00/rezsfx |
| `choke_*` | dinkdonkdork | https://freesound.org/s/360890/ | RezAIT00/rezsfx |
| `choke_*` | Caitlin_100 | https://freesound.org/s/365476/ | RezAIT00/rezsfx |
| `explosion`, `explosion_*`, `wall_brick_*`, `wall_brick_crack`, `wall_concrete_*` | iwanPlays | https://freesound.org/s/567249/ | Leonxlnx/issen |
| `explosion`, `explosion_*` | modusmogulus, derplayer | https://freesound.org/s/737321/ https://freesound.org/s/587193/ https://freesound.org/s/587194/ https://freesound.org/s/784163/ | webdevcody/survive-the-night-fps |
| `explosion` | qubodup | https://freesound.org/s/855893/ | frostburn/amortization2 |
| `explosion_*`, `wall_concrete_*`, `wall_concrete_crack` | AlanCat | https://freesound.org/s/389303/ | Leonxlnx/issen |
| `explosion_*` | felix.blume | https://freesound.org/s/251401/ | AnthonE/Gates |
| `explosion_*` | unfa | https://freesound.org/s/609587/ | jaher/shadow-six |
| `explosion_*` | modusmogulus, Kinoton | https://freesound.org/s/734094/ https://freesound.org/s/516914/ | webdevcody/survive-the-night-fps |
| `fire`, `fire_start` | kingsrow | https://freesound.org/s/181562/ | webdevcody/survive-the-night-fps |
| `fire_start` | ldezem, Jo000 | https://freesound.org/s/386385/ https://freesound.org/s/687010/ | webdevcody/survive-the-night-fps |
| `flash` | modusmogulus | https://freesound.org/s/737326/ | birkmann/zugriff |
| `gasp` | dr_skitz | https://freesound.org/s/353924/ | RezAIT00/rezsfx |
| `gasp`, `impact_water_*` | vero.marengere | https://freesound.org/s/524524/ | jaher/shadow-six |
| `impact_metal_*`, `impact_shield_2` | aust_paul | https://freesound.org/s/30932/ | jaher/shadow-six |
| `impact_sand_*` | modusmogulus | https://freesound.org/s/789388/ | StarKnightt/counter-strike-in-browser |
| `impact_water_*` | rubberduck | https://opengameart.org/content/40-cc0-water-splash-slime-sfx | RezAIT00/rezsfx |
| `headshot_pan`, `headshot_spring`, `headshot_giggle` | RP1312 | https://freesound.org/s/350710/ | RezAIT00/rezsfx |
| `headshot_goose` | antique98 | https://freesound.org/s/160686/ | RezAIT00/rezsfx |
| `headshot_cork` | Vehicle | https://opengameart.org/content/fantasy-accessory-sfx-library | RezAIT00/rezsfx |
| `headshot_cork`, `headshot_giggle` | Reitanna | https://freesound.org/s/264152/ https://freesound.org/s/351170/ | RezAIT00/rezsfx |
| `headshot_horn` | wildebrasje | https://freesound.org/s/126408/ | RezAIT00/rezsfx |
| `headshot_goat` | beskhu | https://freesound.org/s/273911/ | RezAIT00/rezsfx |
| `level_down`, `level_up`, `trap_gift` | frubu | https://freesound.org/s/161552/ | RezAIT00/rezsfx |
| `lift` | simeonleeder | https://freesound.org/s/213382/ | freesound.org |
| `radio` | SEF7 | https://freesound.org/s/701326/ | Warexpor/DarkwoodMP-YokWare |
| `rain_heavy` | macdaddyno1 | https://freesound.org/s/382582/ | RezAIT00/rezsfx |
| `rain_open` | timgormly | https://freesound.org/s/157433/ | RezAIT00/rezsfx |
| `rain_roof` | edsward (now edschaefer) | https://freesound.org/s/397409/ | RezAIT00/rezsfx |
| `wind_winter` | Elanor1995 | https://freesound.org/s/688841/ | freesound.org |
| `wind_blizzard` | DBlover | https://freesound.org/s/405601/ | freesound.org |
| `round_attack`, `round_defend` | germanio | https://freesound.org/s/369912/ | RezAIT00/rezsfx |
| `round_attack`, `round_defend` | johnthewizar | https://freesound.org/s/264787/ | RezAIT00/rezsfx |
| `thunder_far_1` | dr19 | https://freesound.org/s/414064/ | RezAIT00/rezsfx |
| `thunder_far_2` | Littlebrojay | https://freesound.org/s/195436/ | RezAIT00/rezsfx |
| `thunder_far_3` | felix.blume | https://freesound.org/s/155147/ | RezAIT00/rezsfx |
| `thunder_near_1`, `thunder_near_3` | Samulis | https://freesound.org/s/242013/ | RezAIT00/rezsfx |
| `thunder_near_1`, `thunder_near_3` | sophoclesarvanitis | https://freesound.org/s/394070/ | RezAIT00/rezsfx |
| `thunder_near_2` | supercell10 | https://freesound.org/s/336314/ | RezAIT00/rezsfx |
| `zombie/groan_*`, `zombie/turn_*`, `zombie/swing_*` (with the own swing of the knife) | artisticdude | https://opengameart.org/content/zombies-sound-pack | RezAIT00/rezsfx |
| `round_defend` | cabled_mess | https://freesound.org/s/369428/ | RezAIT00/rezsfx |
| `scream_*` | GreatNate98 | https://freesound.org/s/353086/ | RezAIT00/rezsfx |
| `scream_*` | AlineAudio (now tonsil5) | https://freesound.org/s/416840/ | RezAIT00/rezsfx |
| `scream_*` | Reitanna | https://freesound.org/s/344029/ | RezAIT00/rezsfx |
| `scream_*` | Topschool | https://freesound.org/s/360465/ | RezAIT00/rezsfx |
| `scream_*` | ngrib | https://freesound.org/s/381951/ | RezAIT00/rezsfx |
| `siren` | mikewest | https://freesound.org/s/239498/ | jaher/shadow-six |
| `smoke`, `weapons/shield_shot_*` | Themiwa100 | https://freesound.org/s/551429/ | birkmann/zugriff |
| `swim_*` | dawidwmika | https://freesound.org/s/372518/ | cyberced21/project-serotonin |
| `taunt_honk` | DigPro120 | https://freesound.org/s/394655/ | RezAIT00/rezsfx |
| `taunt_knock` | Tombombadil1988 | https://freesound.org/s/351144/ | RezAIT00/rezsfx |
| `taunt_whistle` | deleted_user_4389770 | https://freesound.org/s/241258/ | Mazzega720/irineu-mod |
| `trap_alarm` | Mrtenant | https://freesound.org/s/418705/ | RezAIT00/rezsfx |
| `trap_spring`, `headshot_spring` | reelworldstudio | https://freesound.org/s/161122/ | Mazzega720/irineu-mod |
| `underwater` | Tim_Verberne | https://freesound.org/s/482167/ | cyberced21/project-serotonin |
| `wall_brick_*`, `wall_brick_crack`, `wall_concrete_*` | Squirrel_404 | https://freesound.org/s/829103/ | Leonxlnx/issen |
| `wall_brick_*`, `wall_concrete_*` | xkeril | https://freesound.org/s/703247/ | AnthonE/Gates |
| `wall_brick_*`, `wall_concrete_*` | xkeril | https://freesound.org/s/703248/ | AnthonE/Gates |
| `wall_brick_*`, `wall_concrete_*` | julujanus | https://freesound.org/s/768370/ | AnthonE/Gates |
| `wall_concrete_*` | alienistcog | https://freesound.org/s/125937/ | AnthonE/Gates |
| `wall_sheet_*` | Johnnyfarmer | https://freesound.org/s/209772/ | RezAIT00/rezsfx |
| `wall_wood_*` | TheLittleCrow | https://freesound.org/s/589866/ | jaher/shadow-six |

Commits of the copies: https://github.com/AnthonE/Gates `907e281edcfcb2e96b323cdc3ef6cb7ecac309ba`, https://github.com/Leonxlnx/issen `20b3fdd4a235d4bf1df8492d7f7a745d119418c3`, https://github.com/Mazzega720/irineu-mod `1530ab96ae785b8cb952f77de42b8703aad2a247`, https://github.com/RezAIT00/rezsfx `2c8beb3a016d0521ad2eb37ee7902fe5ad49e1c9`, https://github.com/StarKnightt/counter-strike-in-browser `190a277555ff6a1b7112090fc0a2db3189006db8`, https://github.com/Warexpor/DarkwoodMP-YokWare `a25513f1f6c3066d9dd9c619cbce89d3bafeb94a`, https://github.com/birkmann/zugriff `4d0802ca1f826b073c0235d775681bbbca1e265f`, https://github.com/cyberced21/project-serotonin `bc4dfe6948d14d58c5412039369651883abd0a09`, https://github.com/frostburn/amortization2 `4f96af4fcdd4d290b208a3c980b50a312e4f0a78`, https://github.com/jaher/shadow-six `fe0c992fdecce75507e019b650de697e8011fb7a`, https://github.com/webdevcody/survive-the-night-fps `9e32eb4514c27d6e418718b9ef3b7fe13297ac0e`.

## Breaking glass

`glass_crack_*`, `glass_break_*`, `glass_car_*`, `glass_step_*`, `impact_glass_*` and `break_glass` in `mods/base/assets/sounds/` are recordings of real glass from Freesound, all released as CC0 1.0. `tools/assets/sounds_glass.py` cuts them to length, sets their loudness and puts one recording for the burst and another for the landing together. The table in it says which recording is used where.

| Recording | Author | Taken from |
| --- | --- | --- |
| [Breaking Glass Sounds](https://freesound.org/people/C_Rogers/packs/12990/), numbers 203368 to 203381 | C_Rogers | https://github.com/yGabrielT/MonoCromo, commit `7a8039b0ef32f4ce314add560f767cf427be8cc7`, with the licence file of Freesound |
| [Glass Break](https://freesound.org/people/unfa/sounds/221528/) | unfa | https://github.com/Leonxlnx/issen, commit `20b3fdd4a235d4bf1df8492d7f7a745d119418c3`, `audio/CREDITS.md` |
| [Glass Shattering and Falling](https://freesound.org/people/221Beimesche/sounds/336425/) | 221Beimesche | the same |

## Fire and smoke

`tools/assets/effect_pictures.py` makes `src/Game/effects` from these files. Cells are cut out, resized and freed of dark edges. `muzzle.png` is composed from several of them.

| Files | Source | Loaded from |
|---|---|---|
| `explosion.png`, `smoke.png`, `flames.png`, `fireball.png`, gas in `muzzle.png` | Explosion02HD, WispySmoke01, Flame02, FireBall01 and FireBall04 from [Free VFX image sequences and flipbooks](https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks) by Unity Technologies (Unity Labs Paris), released there under CC0 (seen 2026-12-30) | https://github.com/g0ddest/renethack, commit `9bde1b91693183640c6c5fecf904df451240a2c8`, `client/godot/art/cc0/unity-labs` |
| `fountain.png` | computed from drops by `tools/assets/fountain_pictures.py`, no source | |
| `smoke_billows.png` | computed by `tools/assets/smoke_noise.py`, no source | |
| tongues in `muzzle.png` | muzzle_01, 03, 04 and 05 from [Particle Pack](https://kenney.nl/assets/particle-pack) by Kenney, CC0 | https://github.com/Calinou/kenney-particle-pack, commit `ab7086639ee73be31abd87feb21bf1402d4e8144` |

## Rifles after a high-poly model

`rifle_heavy*`, `rifle_heavy_scoped*` and `rifle_budget*` in `mods/base/assets/weapons` start from the shapes of [High-poly AK-47](https://opengameart.org/content/high-poly-ak-47) by Lamoot, released as CC0 1.0 (file `highpoly_ak47.blend`, seen 2026-12-30). `tools/assets/weapons_wood_rifles.py` reduces them, turns faces around that look inwards, moves the front sight up to the line of the rear one and adds finishes, engraving, muzzles, scope mount and bore. Stock, handguard and magazine of `rifle_budget` are own parts. The source has no textures, and no maker, name or marking of a real product is part of our models. The sounds of `rifle_heavy_scoped` are made from those of `rifle_heavy` by `weapon_sound_variants.py`. All other firearms are own drawings.

## Body of the figures

`tools/assets/human_prepare.py` makes `human.npz` from the free base mesh of MakeHuman. Only data that the project releases as CC0 1.0 is read (`LICENSE.md`, part C, and `LICENSE.ASSETS.md` there), all from the folder `src/mpfb/data`:

- `3dobjs/base.obj`: base mesh and markers of the joints. The file itself says that it is CC0.
- `targets/macrodetails/`: the shapes named in the script for sex, age, muscles and proportions.
- `rigs/standard/rig.game_engine.json` and `weights.game_engine.json`: places of the bones and weights.

The program code of MakeHuman and MPFB (GPL and AGPL) is not used and not part of this repository. It gives the figures their skeleton and the gloves their shape. The people themselves come from the models below, see "Models made by AI".

## Movement of the figures

`tools/assets/motion_prepare.py` makes `motion.npz` from animations of Mesh2Motion. `LICENSE-CC0.MD` there releases all 3D models, rigs and animations as CC0 1.0. Used are only these files from `static/assets/human/animations`, no models and no program code:

`rifle-idle`, `rifle-walk`, `rifle-run`, `walk-backwards`, `strafe-left`, `strafe-right`, `jog`, `sprint`, `crouch-idle`, `crouch-walk`, `jump-air`, `death-a`, `death-b`, `death-c`, `death-d`, `hit-chest`, `hit-head`, `grenade-throw`, `rifle-reload`, `pistol-reload` (each `.glb`).

`tools/assets/motion.py` transfers them to our skeleton. How the arms hold a weapon is calculated there and does not come from the library.

## Pictures of the front page

`docs/bilder/` is our own work under CC0: drawn with HTML and SVG, with screenshots of the game and views of our own models. The lettering uses the font Sofia Sans (SIL Open Font License 1.1). `src/Game/icon.png` and `packaging/icon.ico` are our own work under CC0, too.

## Models made by AI

These models were made with an AI and are published as CC0 1.0 by the site named here. `photo_hen.py` makes the chickens small, colors them and cuts them into the parts that move. `figure_soldier.py` and `figure_civilian.py` give the people masks, other faces and colors, `figure_gear.py` adds the hats, goggles, night vision, headset and backpack of the defenders, which are our own, `figure_fit.py` puts everything onto our skeleton, `head_back.py` moves heads that sit too far forward back over the shoulders, `figure_pictures.py` stores the pictures once for all. Their gloves are our own, from `figures.py`. `figure_zombie.py` makes the zombies: dead skin, wounds, blood and dirt are painted by the script, and their bare hands (`zombie_hands_*.ktx2`) come from `zombie_hands.py`.

| File | Model | Source | License |
|---|---|---|---|
| `chicken_brown.glb`, `chicken_white.glb`, `chicken_black.glb` | Chicken (light version), AI-made | https://grab3d.com/models/animals/chicken/ | CC0 1.0 |
| `characters/operator*.glb` and `operator*.ktx2`, vest in `raider.glb` and `raider_3.glb` (`raider*_vest_*.ktx2`) | Soldier (rigged), AI-made (Meshy) | https://grab3d.com/models/characters/soldier/ | CC0 1.0 |
| `characters/raider.glb`, `raider_arms.glb`, `raider_3*.glb` with their `.ktx2`, bare arms in `operator_5*` | Man in T-Shirt and Jeans (rigged), AI-made (Meshy) | https://grab3d.com/models/characters/man-in-t-shirt/ | CC0 1.0 |
| `characters/raider_2*.glb`, `raider_4*.glb` with their `.ktx2` | Hiker (rigged), AI-made (Meshy) | https://grab3d.com/models/characters/hiker/ | CC0 1.0 |
| `characters/zombie.glb`, `zombie_arms.glb`, `zombie_3*.glb` with their `.ktx2` | Man in T-Shirt and Jeans (rigged), AI-made (Meshy) | https://grab3d.com/models/characters/man-in-t-shirt/ | CC0 1.0 |
| `characters/zombie_2*.glb`, `zombie_4*.glb` with their `.ktx2` | Hiker (rigged), AI-made (Meshy) | https://grab3d.com/models/characters/hiker/ | CC0 1.0 |
