"""Layouts of the three VESPER locations (used by gen_levels.py).

Every act is a function that receives the Level class and returns a filled Level.
Coordinates are cells: x to the right, y down. room()/carve() take inclusive ranges.
Props: prop(name, x, y) puts the bottom-centre of the sprite at (x, y); a cell (cx, cy)
has its centre at (cx + 0.5, cy + 0.5) and its bottom edge at y = cy + 1.
"""

CRYPT_LIGHT = (1.0, 0.7, 0.45)
CHURCH_LIGHT = (1.0, 0.76, 0.52)
HALL_LIGHT = (1.0, 0.6, 0.38)


# ======================================================================================
# Act I — the crypt under the church (smallest, darkest)
# ======================================================================================
def act1(Level):
    L = Level("Act I - crypt", 40, 34, face_h=2, floor="slab_dark", ambient=(0.55, 0.6, 0.8, 0.06))
    L.hiding_sprite = "coffin_open"   # hide in an open coffin

    # ---- rooms ----
    L.room("hall", 13, 7, 26, 18, light=0.65, color=CRYPT_LIGHT)
    L.paint(17, 9, 22, 16, "teal_stain")
    L.room("ossuary", 2, 8, 9, 16, floor="slab_black", light=0.55, color=CRYPT_LIGHT)
    L.room("storeroom", 30, 8, 37, 16, floor="slab_olive", light=0.55, color=CRYPT_LIGHT)
    L.room("start", 15, 24, 24, 31, floor="slab_dark", light=0.55, color=CRYPT_LIGHT)
    L.room("cell", 2, 22, 11, 31, floor="brown", light=0.58, color=CRYPT_LIGHT)
    L.room("tombs", 28, 22, 37, 31, floor="slab_black", light=0.5, color=CRYPT_LIGHT)

    # ---- passages ----
    L.carve(19, 2, 20, 6)            # exit passage behind the gate (north wall of the hall)
    L.carve(10, 12, 12, 13)          # ossuary <-> hall
    L.carve(27, 12, 29, 13)          # hall <-> storeroom
    L.carve(19, 19, 20, 23)          # hall <-> start
    L.carve(5, 17, 6, 21)            # ossuary <-> cell
    L.carve(33, 17, 34, 21)          # storeroom <-> tombs
    L.carve(12, 27, 14, 28)          # cell <-> start
    L.carve(25, 27, 27, 28)          # start <-> tombs

    # ---- gate and exit ----
    L.put_run("D", 19, 20, 6)
    L.put_run("X", 19, 20, 2)
    L.prop("stairs_up", 20, 4)
    L.prop("gate_closed", 20, 7)     # the builder swaps it for gate_open when the levers are pulled
    L.prop("cross_inverted_wall", 16.5, 7)
    L.prop("cross_inverted_wall", 23.5, 7)
    L.prop("candle_stand", 17.5, 8.2)
    L.prop("candle_stand", 22.5, 8.2)

    # ---- player start ----
    L.put("P", 19, 29)
    L.thought(20, 28, "act1_start")
    L.prop("trapdoor", 20.5, 31)
    L.prop("sack", 16, 25.2)
    L.prop("crate", 23.5, 25.2)
    L.prop("crate_stack", 24.5, 25.2)
    L.prop("candle", 16.5, 30.8)
    L.note(22, 30, "wanted_1")
    L.prop("blood_stain", 17.5, 28.5)

    # ---- hall: coffins along the walls, guard ----
    for y in (11, 14, 17):
        L.prop("coffin", 14.5, y)
        L.prop("coffin", 25.5, y)
    L.put("H", 14, 18)               # open coffin (hiding spot)
    L.prop("skull", 18.5, 10)
    L.prop("bones", 21.5, 15.5)
    L.prop("ritual_circle", 20, 14.5)
    L.prop("chains_wall", 14.5, 7)
    L.prop("chains_wall", 25.5, 7)
    L.put("4", 17, 12)
    L.put("d", 22, 12)
    L.put("d", 22, 15)
    L.put("d", 17, 15)
    L.thought(20, 9, "act1_door")
    L.thought(18, 17, "act1_smell")
    L.note(23, 10, "journal_1")

    # ---- ossuary (lever 1) ----
    L.put("L", 5, 8)
    L.prop("bones", 3.5, 10)
    L.prop("skull", 8.5, 9.4)
    L.prop("skull", 2.5, 15.8)
    L.prop("cage", 2.5, 13)
    L.prop("cage", 9.5, 15.2)
    L.prop("chains_wall", 3.5, 8)
    L.prop("chains_wall", 8.5, 8)
    L.prop("bones", 7.5, 13.5)
    L.put("1", 3, 11)
    L.put("a", 8, 11)
    L.put("a", 8, 14)
    L.put("a", 4, 14)

    # ---- storeroom (lever 2) ----
    L.put("L", 35, 8)
    L.prop("crates_wide", 31.5, 9.2)
    L.prop("rf_barrel", 37.5, 9.2)
    L.prop("rf_barrel", 36.5, 9.4)
    L.prop("sack", 30.5, 16.2)
    L.prop("crate", 37.5, 16.2)
    L.prop("crate_stack", 37.5, 14.4)
    L.prop("cage", 30.5, 13.6)
    L.put("2", 32, 11)
    L.put("b", 35, 11)
    L.put("b", 35, 15)
    L.put("b", 32, 15)
    L.put("B", 36, 12)
    L.note(31, 15, "cult_rules")
    L.put("H", 34, 9)
    L.prop("crates_wide", 33.5, 9.2)

    # ---- the brother's cell (lever 3) ----
    L.put("L", 9, 22)
    L.prop("table", 4, 24)
    L.prop("lectern", 7.5, 23.4)
    L.prop("cross_wall", 3.5, 22)
    L.prop("bookshelf", 5.5, 22)
    L.prop("sack", 2.5, 31.2)
    L.prop("candle", 11.5, 30.8)
    L.note(4, 25, "flyer")
    L.put("3", 7, 28)
    L.put("c", 3, 28)
    L.thought(9, 26, "act1_guard")

    # ---- tombs ----
    for x in (30.5, 33.5, 36.5):
        L.prop("coffin", x, 25)
    L.put("H", 30, 29)
    L.prop("bones", 34.5, 29.5)
    L.prop("skull", 36.5, 30.6)
    L.prop("blood_stain", 33, 27.5)
    L.put("B", 36, 28)
    return L


# ======================================================================================
# Act II — the main corridor of the church with rooms (biggest)
# ======================================================================================
def act2(Level):
    L = Level("Act II - corridor", 84, 47, face_h=3, floor="brown_stain", ambient=(0.55, 0.6, 0.85, 0.08))
    L.hiding_sprite = "crates_wide"

    # ---- main corridor with a red carpet towards the great door ----
    L.room("corridor_w", 3, 20, 28, 26, light=0.7, color=CHURCH_LIGHT)
    L.room("corridor_m", 29, 20, 54, 26, light=0.7, color=CHURCH_LIGHT)
    L.room("corridor_e", 55, 20, 80, 26, light=0.7, color=CHURCH_LIGHT)
    L.paint(4, 22, 79, 24, "carpet")
    L.paint(75, 20, 76, 21, "carpet")

    # ---- rooms north of the corridor ----
    L.room("archive", 3, 6, 16, 14, floor="slab_red")
    L.room("clippings", 20, 6, 33, 14, floor="brown")
    L.room("chapel", 37, 6, 54, 14, floor="teal")
    L.room("key_room", 58, 6, 69, 14, floor="slab_olive", light=0.6)
    L.paint(40, 7, 51, 13, "teal_stain")
    # ---- rooms south of the corridor ----
    L.room("dormitory", 3, 32, 18, 42, floor="brown")
    L.room("storage", 22, 32, 35, 42, floor="slab_dark", light=0.55)
    L.room("refectory", 39, 32, 56, 42, floor="slab_red")
    L.room("herbs", 60, 32, 80, 42, floor="slab_olive", light=0.6)

    # ---- doorways through the thick walls ----
    for x in (9, 26, 45, 63):
        L.carve(x, 15, x + 1, 19, "brown_stain")
    for x in (10, 28, 47, 69):
        L.carve(x, 27, x + 1, 31, "brown_stain")

    # ---- the great door (key) at the east end ----
    L.carve(75, 13, 76, 19, "brown_stain")
    L.put_run("D", 75, 76, 19)
    L.put_run("X", 75, 76, 13)
    L.prop("door_closed", 76, 20)
    L.prop("statue_hooded", 73.5, 21.2)
    L.prop("statue_hooded", 78.5, 21.2)
    L.prop("brazier", 72.5, 25.6)
    L.prop("brazier", 79.5, 25.6)

    # ---- corridor dressing: columns, banners, windows, candles ----
    # columns are "overhead": Kain walks under them (drawn above him, no collider)
    for x in (6.5, 14.5, 21.5, 31.5, 39.5, 52.5, 59.5, 68.5):
        L.prop("rf_column", x, 21, layer="overhead")
    for x in (6.5, 15.5, 22.5, 33.5, 41.5, 53.5, 62.5, 74.5):
        L.prop("rf_column", x, 27, layer="overhead")
    for x in (4, 18, 35, 49, 56, 71.5):
        L.prop("rf_window", x, 20)
        L.light(x, 22, 4.5, 0.45, (0.55, 0.65, 1.0), kind="window")
    for x in (12.5, 29.5, 43, 66.5):
        L.prop("rf_banner_red", x, 19.6)
    for x in (8, 24.5, 47.5, 61.5):
        L.prop("candle_stand", x, 26.6)
    L.prop("trapdoor", 4.5, 24)
    L.put("P", 5, 23)
    L.thought(7, 23, "act2_start")
    L.note(11, 25, "wanted_2")

    # corridor patrols
    L.put("1", 16, 21)
    L.put("a", 58, 21)
    L.put("2", 65, 25)
    L.put("b", 30, 25)

    # ---- archive: bookshelves, records about the "vessel" ----
    for x in (4.5, 7.5, 12.5, 15.5):
        L.prop("bookshelf", x, 6)
    L.prop("table", 6, 10)
    L.prop("table", 13, 10)
    L.prop("rf_books", 9.5, 12.5)
    L.prop("candle", 10.5, 7.5)
    L.note(6, 11, "journal_2")
    L.note(13, 11, "vessel_card")
    L.put("B", 15, 13)

    # ---- clippings room: the wall of newspaper cuttings ----
    for x, y in ((21.5, 3.6), (22.5, 4.4), (23.5, 3.4), (24.5, 4.6), (28.5, 3.5), (29.5, 4.5), (30.5, 3.3),
                 (31.5, 4.2), (32.5, 3.8), (25.5, 3.9)):
        L.prop("poster", x, y + 1.4)
    L.prop("table", 24, 9)
    L.prop("table", 30, 9)
    L.prop("candle_stand", 27, 13.6)
    L.note(23, 10, "news_cult")
    L.note(27, 8, "news_murder")
    L.note(31, 10, "news_missing")
    L.thought(27, 11, "act2_family")
    L.put("H", 21, 13)

    # ---- chapel: pews, a praying cultist ----
    L.prop("cross_stand", 45.5, 7.2)
    L.prop("lectern", 45.5, 8.6)
    L.prop("candle_stand", 42.5, 7.6)
    L.prop("candle_stand", 49, 7.6)
    L.prop("rf_banner_red_big", 39.5, 5.4)
    L.prop("rf_banner_red_big", 52, 5.4)
    for y in (10.6, 12.6):
        L.prop("pew", 42, y)
        L.prop("pew", 49.5, y)
    L.put("5", 46, 9)
    L.facings["5"] = (0, 1)          # prays facing the cross (back to the door)
    L.thought(46, 13, "act2_voice")

    # ---- key room (brother Luka): the key on a lectern, two guards ----
    L.prop("lectern", 64, 7.4)
    L.put("K", 64, 8)
    L.prop("bookshelf", 59.5, 6)
    L.prop("bookshelf", 68.5, 6)
    L.prop("candle_stand", 61.5, 7.6)
    L.prop("candle_stand", 66.5, 7.6)
    L.prop("cross_inverted_wall", 64, 5.6)
    L.put("3", 59, 10)
    L.put("c", 68, 10)
    L.put("4", 67, 13)
    L.put("d", 67, 8)
    L.note(60, 13, "journal_3")
    L.thought(64, 16, "act2_key")

    # ---- dormitory: plank bunks ----
    for x in (5.5, 10.5, 15.5):
        L.prop("rf_planks", x, 34.4)
        L.prop("sack", x - 1, 33.6)
    for x in (5.5, 15.5):
        L.prop("rf_planks", x, 41.6)
    L.prop("candle", 9, 40.5)
    L.put("H", 17, 38)
    L.put("B", 4, 38)

    # ---- storage ----
    L.prop("crates_wide", 24, 33.4)
    L.prop("crate_stack", 26.5, 33.4)
    L.prop("rf_barrel", 33.5, 33.4)
    L.prop("rf_barrel", 34.5, 33.6)
    L.prop("sack", 23, 41.6)
    L.prop("sack", 24, 42)
    L.prop("crate", 34.5, 41.6)
    L.prop("crates_wide", 31, 39)
    L.put("H", 25, 38)
    L.put("B", 33, 37)

    # ---- refectory: long tables, a cultist on watch ----
    for x in (43.5, 52):
        L.prop("table", x, 36)
        L.prop("table", x, 40)
    L.prop("rf_vase", 41, 33.2)
    L.prop("rf_vase", 55, 33.2)
    L.put("6", 40, 34)
    L.put("f", 55, 34)
    L.put("f", 55, 42)
    L.put("f", 40, 42)

    # ---- herb room: where the "calming mixture" is made ----
    L.prop("table", 64, 35)
    L.prop("table", 71, 35)
    L.prop("brazier", 77.5, 34.6)
    L.prop("sack", 61, 41.6)
    L.prop("sack", 62, 42)
    L.prop("rf_barrel", 79.5, 41.6)
    L.prop("rf_barrel_small", 78, 41.8)
    L.prop("rf_vase_small", 66.5, 34.2)
    L.note(71, 36, "herbs")
    L.put("B", 63, 40)
    return L


# ======================================================================================
# Act III — the great hall with the altar (grand, gloomy)
# ======================================================================================
def act3(Level):
    L = Level("Act III - great hall", 46, 62, face_h=3, floor="teal_stain", ambient=(0.65, 0.45, 0.5, 0.06))
    L.hiding_sprite = "pew_broken"

    L.room("nave", 4, 9, 41, 44, light=0.5, color=HALL_LIGHT)
    L.paint(4, 9, 10, 44, "slab_black")     # side aisles
    L.paint(35, 9, 41, 44, "slab_black")
    L.paint(14, 9, 31, 18, "slab_red")      # the dais around the altar
    L.paint(21, 15, 24, 44, "carpet")
    L.room("vestibule", 17, 50, 28, 58, floor="slab_dark", light=0.6, color=HALL_LIGHT)
    L.carve(21, 45, 24, 49, "carpet")

    # ---- north wall: rose window, stained glass, banners ----
    L.prop("rf_rose_window", 22.5, 9)
    L.light(22.5, 11.5, 9, 0.5, (0.75, 0.25, 0.25), kind="window")   # red light through the rose window
    for x in (8, 16, 29, 37):
        L.prop("rf_window", x, 9)
        L.light(x, 11, 5, 0.4, (0.55, 0.6, 1.0), kind="window")
    for x in (12, 33):
        L.prop("rf_banner_red_big", x, 8.6)

    # ---- the altar and the leader ----
    L.prop("altar_big", 22.5, 13)
    L.prop("ritual_circle", 22.5, 18.5)
    L.prop("brazier", 17, 13.4)
    L.prop("brazier", 28, 13.4)
    L.prop("candle_stand", 19.5, 11.2)
    L.prop("candle_stand", 25.5, 11.2)
    L.prop("statue_hooded", 15, 11)
    L.prop("statue_hooded", 30, 11)
    L.prop("blood_stain", 20, 20.5)
    L.put("A", 22, 14)
    L.put("C", 22, 16)
    # the boss fight happens on the dais and in front of it (cells x0, y0, x1, y1)
    L.arena = (14.5, 13.8, 30.5, 22.8)

    # ---- columns between the nave and the aisles ----
    for y in (16, 22, 28, 34, 40):
        L.prop("rf_pillar", 12.5, y)
        L.prop("rf_pillar", 33.5, y)
    # ---- pews, moved away from the carpet: the brothers stand along it ----
    for y in (24, 26.2, 28.4, 30.6, 32.8, 35, 37.2, 39.4):
        for x in (15, 18, 28, 31):
            L.prop("pew", x, y)
    # ---- the ceremony: brothers in two rows along the carpet, facing the aisle ----
    for y in (25, 28, 31, 34, 37, 40):
        L.put("S", 20, y)
        L.put("S", 25, y)
    # candles in the brothers' hands: a warm path of light up the carpet to the altar
    for y in (26, 32, 38):
        L.light(23, y, 4.0, 0.45, (1.0, 0.55, 0.35), flicker=True)
    # ---- side aisles: statues, candles, braziers ----
    for y in (14, 26, 38):
        L.prop("statue_hooded", 4.6, y)
        L.prop("statue_hooded", 41.4, y)
    for y in (20, 32, 43.6):
        L.prop("candle_stand", 5, y)
        L.prop("candle_stand", 41, y)
    L.prop("skull", 9.5, 35.6)
    L.prop("bones", 37.5, 18.5)
    L.prop("blood_stain", 7.5, 41)

    # ---- notes, a battery, Kain's thoughts on the way to the altar ----
    L.note(6, 17, "rite")
    L.note(39, 15, "leader_letter")
    L.put("B", 9, 24)
    L.put("B", 36, 36)
    L.thought(22, 34, "act3_altar")

    # ---- vestibule (entrance) ----
    L.put("P", 22, 56)
    L.thought(22, 53, "act3_start")
    L.note(19, 55, "news_search")
    L.prop("brazier", 18, 51.4)
    L.prop("brazier", 27.5, 51.4)
    L.prop("rf_banner_red", 20, 49.6)
    L.prop("rf_banner_red", 25.5, 49.6)
    L.prop("rf_vase", 18.5, 58)
    L.prop("rf_vase", 27, 58)
    return L
