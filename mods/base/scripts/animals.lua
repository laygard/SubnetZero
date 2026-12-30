-- Chickens on maps that have zones named "chickens". They are only there to be looked at: nobody bumps into them, no bullet
-- stops at them, and they never die. The host can switch them off with the rule "animals".
local HENS, CHICKS = 7, 3
local SENSES = 8         -- meters around a shot or an explosion in which they panic
local SHY = 2.2          -- meters they keep between themselves and players who run
local COMES_BACK = 20    -- seconds until one that was hit comes back
local CELL = 0.5         -- places on the ground have this distance
local THINK = 0.1        -- seconds
local FLIES, CLIMBS = 2.6, 3.1 -- meters per second of one that was hit
local FREE_WAY = 6.5     -- meters it gets before it is gone
local TURNS = { 0, 0.5, -0.5, 1, -1, 1.6, -1.6, 2.3, -2.3, 3.1 }
local HEN = { size = { 0.3, 0.44, 0.36 }, walk = 0.42, run = 3.4, voice = "cluck", takes = 5 }
local CHICK = { size = { 0.08, 0.13, 0.1 }, walk = 0.3, run = 1.9, voice = "peep", takes = 3, model = "assets/props/chick.glb" }
local COLORS = { "white", "brown", "black" }

local ground, places = nil, {} -- height of the ground by cell, and the same as a list
local looked_at -- the zone they belong to
local animals = {}
local coming_back = 0
local match_number = 0

local function key(x, z)
    return math.floor(x / CELL + 0.5) * 4096 + math.floor(z / CELL + 0.5)
end

--- Everything around loose things stays free, so that nobody walks through a crate.
local function look_around()
    ground, places = {}, {}
    for _, place in ipairs(game.places(2000, 0, "chickens")) do
        ground[key(place.x, place.z)] = place.y
        places[#places + 1] = place
    end
    for _, piece in ipairs(game.decor()) do
        local kind, there = game.decor_type(piece.type), piece.position
        local reach = kind and math.max(kind.size.x, kind.size.z) / 2 + 0.2 or 0.5
        local cells = math.ceil(reach / CELL)
        for i = -cells, cells do
            for k = -cells, cells do
                local x, z = there.x + i * CELL, there.z + k * CELL
                local height = ground[key(x, z)]
                if height and i * i + k * k <= cells * cells and math.abs(height - there.y) < 1 then ground[key(x, z)] = nil end
            end
        end
    end
    for i = #places, 1, -1 do
        if not ground[key(places[i].x, places[i].z)] then
            places[i] = places[#places]
            places[#places] = nil
        end
    end
end

--- Meters one can go in a direction on level ground, at most as far as wanted.
local function way_free(x, y, z, dx, dz, far)
    local gone = 0
    while gone < far do
        gone = math.min(far, gone + CELL * 0.4)
        local height = ground[key(x + dx * gone, z + dz * gone)]
        if not height or math.abs(height - y) > 0.05 then return gone - CELL * 0.4 end
    end
    return far
end

local function say(animal, name, takes, range)
    game.sound("assets/sounds/chicken_" .. name .. "_" .. math.random(takes) .. ".ogg", animal.entity:position(), range)
end

local function stop(animal, seconds)
    animal.left = 0
    animal.pause = seconds
    animal.entity:set_velocity { 0, 0, 0 }
end

local function go(animal, dx, dz, far, speed)
    animal.left = far / speed
    animal.entity:set_velocity { dx * speed, 0, dz * speed }
end

--- Runs off into the direction that leads away best and is free for the longest time.
local function flee(animal, from)
    local place = animal.entity:position()
    local ax, az = place.x - from.x, place.z - from.z
    local length = math.max(math.sqrt(ax * ax + az * az), 0.01)
    local best, bx, bz, far
    for i = 0, 15 do
        local turn = i * math.pi / 8 + math.random() * 0.3
        local dx, dz = math.sin(turn), math.cos(turn)
        local free = way_free(place.x, animal.y, place.z, dx, dz, 5)
        local worth = free * (1.1 + (dx * ax + dz * az) / length)
        if free > 0.3 and (not best or worth > best) then best, bx, bz, far = worth, dx, dz, free end
    end
    if best then go(animal, bx, bz, far, animal.kind.run * (0.85 + 0.3 * math.random())) end
end

local function panic(animal, from, seconds)
    local now = game.time()
    if now > animal.afraid and now > animal.quiet then
        if animal.kind == HEN then say(animal, "cackle", 4, 32) else say(animal, "peep", 3, 16) end
        if math.random() < 0.6 and animal.kind == HEN then say(animal, "flutter", 3, 18) end
        animal.quiet = now + 1.5 + math.random()
    end
    animal.afraid, animal.from = now + seconds, from
    flee(animal, from)
end

--- Whoever touches a wall stays there in the air, so it takes the way that is free and closest to the wished one.
local function way_up(place, dx, dz)
    local best, farthest
    for _, turn in ipairs(TURNS) do
        local c, s = math.cos(turn), math.sin(turn)
        local way = { (dx * c - dz * s) * FLIES, CLIMBS, (dx * s + dz * c) * FLIES }
        local seen = game.raycast(place, way, FREE_WAY, true)
        if not seen.hit then return way end
        if not best or seen.distance > farthest then best, farthest = way, seen.distance end
    end
    local above = game.raycast(place, { 0, 1, 0 }, FREE_WAY, true)
    if not above.hit or above.distance > farthest then return { 0, CLIMBS, 0 } end
    return best
end

--- Feathers fly, the bird flaps away over the heads and is gone for a while.
local function flutter_off(animal, from)
    local place = animal.entity:position()
    say(animal, animal.kind == HEN and "cackle" or "peep", animal.kind == HEN and 4 or 3, 35)
    say(animal, "flutter", 3, 22)
    for _ = 1, animal.kind == HEN and 7 or 2 do
        game.spawn {
            position = { place.x + math.random() * 0.2 - 0.1, place.y + 0.05, place.z + math.random() * 0.2 - 0.1 }, size = { 0.08, 0.05, 0.08 },
            model = "assets/props/feather.glb", rotation = { math.random(-40, 40), math.random(0, 359), math.random(-40, 40) },
            velocity = { math.random() * 2 - 1, 0.7 + math.random() * 1.2, math.random() * 2 - 1 }, gravity = 0.09, lifetime = 1.6 + math.random(),
        }
    end
    local dx, dz = place.x - from.x, place.z - from.z
    local length = math.sqrt(dx * dx + dz * dz)
    if length < 0.2 then
        local turn = math.random() * 6.28
        dx, dz, length = math.sin(turn), math.cos(turn), 1
    end
    animal.gone = game.time() + 1.5
    animal.entity:set_velocity(way_up(place, dx / length, dz / length))
end

-- ---------- One step of thinking ----------

local function wander(animal)
    local place = animal.entity:position()
    local turn, far = math.random() * 6.28, 0.4 + math.random() * 2.2
    local hen = animal.hen
    if hen and hen.entity:exists() and not hen.gone then
        -- Chicks stay close to their hen.
        local there = hen.entity:position()
        local x, z = there.x - place.x, there.z - place.z
        local away = math.sqrt(x * x + z * z)
        if away > 0.9 then turn, far = math.atan(x, z) + math.random() * 0.6 - 0.3, away - 0.4 end
    end
    local dx, dz = math.sin(turn), math.cos(turn)
    far = way_free(place.x, animal.y, place.z, dx, dz, far)
    if far < 0.25 then
        animal.pause = 0.2
        return
    end
    go(animal, dx, dz, far, animal.kind.walk * (0.8 + math.random() * 0.5) * (hen and far > 1 and 2 or 1))
end

local function somebody_close(place, players)
    for _, there in ipairs(players) do
        local x, y, z = there.x - place.x, there.y - place.y, there.z - place.z
        if x * x + y * y + z * z < SHY * SHY then return there end
    end
end

local function think(animal, now, players)
    if animal.gone then
        if now > animal.gone then animal.entity:remove() end
        return
    end
    animal.left = animal.left - THINK
    local place = animal.entity:position()
    if now < animal.afraid then
        if animal.left <= 0 then flee(animal, animal.from) end
        return
    end
    local there = somebody_close(place, players)
    if there then
        if animal.left <= 0 or not animal.shy then
            animal.shy = true
            flee(animal, there)
        end
        return
    end
    if animal.shy then
        animal.shy = false
        stop(animal, 0.5 + math.random())
    elseif animal.left <= 0 then
        if animal.left > -THINK then stop(animal, animal.hen and math.random() * 1.5 or 1 + math.random() * 5) end
        animal.pause = animal.pause - THINK
        if animal.pause <= 0 then wander(animal) end
    end
    if now > animal.talks then
        say(animal, animal.kind.voice, animal.kind.takes, 11)
        animal.talks = now + 9 + math.random() * 22
    end
end

-- ---------- Coming and going ----------

local function clear()
    for _, animal in ipairs(animals) do
        if animal.entity:exists() then animal.entity:remove() end
    end
    animals = {}
end

local function count(kind)
    local number = 0
    for _, animal in ipairs(animals) do
        if animal.kind == kind then number = number + 1 end
    end
    return number
end

--- A free place, not right in front of somebody.
local function find_place(near)
    local seen = {}
    for _, player in ipairs(game.players()) do
        if player:alive() then seen[#seen + 1] = player:position() end
    end
    local best, most
    for _ = 1, 14 do
        local place, room = places[math.random(#places)], 99
        for _, there in ipairs(seen) do
            room = math.min(room, math.sqrt((there.x - place.x) ^ 2 + (there.z - place.z) ^ 2))
        end
        if near then room = math.min(room, 6) - math.sqrt((near.x - place.x) ^ 2 + (near.z - place.z) ^ 2) * 3 end
        if not best or room > most then best, most = place, room end
    end
    return best
end

local function add(kind, hen)
    local place = find_place(hen and hen.entity:position())
    local entity = game.spawn {
        position = { place.x, place.y + kind.size[2] / 2, place.z }, size = kind.size, rotation = { 0, math.random(0, 359), 0 }, color = "#e8e0d0",
        model = kind.model or "assets/props/chicken_" .. COLORS[math.random(#COLORS)] .. ".glb", lifetime = 3600, senses = SENSES,
    }
    local now = game.time()
    animals[#animals + 1] = {
        entity = entity, kind = kind, hen = hen, y = place.y, left = 0, pause = math.random() * 3, afraid = 0, quiet = 0, talks = now + math.random() * 20,
    }
end

local function fill()
    for i = #animals, 1, -1 do
        if not animals[i].entity:exists() then
            if animals[i].gone then
                coming_back = coming_back + 1
                local number = match_number
                game.after(COMES_BACK, function()
                    if number == match_number then coming_back = coming_back - 1 end
                end)
            end
            table.remove(animals, i)
        end
    end
    local zone = game.zone("chickens")
    if not zone or match.setting("animals") < 0.5 then
        if #animals > 0 then clear() end
        return
    end
    -- The next match may be on another map.
    local name = zone.position.x .. " " .. zone.position.z
    if not ground or name ~= looked_at then
        looked_at = name
        look_around()
    end
    -- Small zones get fewer of them.
    local hens = math.min(HENS, math.floor(#places / 40))
    if hens == 0 or #animals + coming_back >= hens + CHICKS then return end
    if count(HEN) < hens then
        add(HEN)
    else
        for _, animal in ipairs(animals) do
            if animal.kind == HEN and not animal.gone then
                add(CHICK, animal)
                break
            end
        end
    end
end

game.every(0.5, fill)

game.every(THINK, function()
    if #animals == 0 then return end
    local players, now = {}, game.time()
    for _, player in ipairs(game.players()) do
        if player:alive() then
            local speed = player:velocity()
            -- Who sneaks does not frighten them.
            if speed.x * speed.x + speed.z * speed.z > 9 then players[#players + 1] = player:position() end
        end
    end
    for _, animal in ipairs(animals) do
        if animal.entity:exists() then think(animal, now, players) end
    end
end)

game.on("EntityAlarmed", function(event)
    if not event.entity then return end
    for _, animal in ipairs(animals) do
        if animal.entity.id == event.entity.id and not animal.gone then
            if event.hit then flutter_off(animal, event.position) else panic(animal, event.position, 2 + math.random() * 1.5) end
            return
        end
    end
end)

game.on("MatchStart", function()
    match_number = match_number + 1
    coming_back = 0
    ground = nil
    clear()
end)
