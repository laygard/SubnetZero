-- A thrown banana peel stays on the ground. Whoever steps on it slips and slides on without being able to shoot.
local WEAPON = "fun:banana_peel"
local MOST = 4            -- peels of one player at the same time, then the oldest one disappears
local LIES = 60           -- seconds
local CAREFUL = 1.5       -- seconds in which the one who has thrown it does not slip
local SLIDES = 1.7        -- seconds
local SIZE = { 0.44, 0.1, 0.44 }

local peels = {}          -- by entity id: entity, owner (player id), since

local function forget(id)
    local peel = peels[id]
    peels[id] = nil
    if peel and peel.entity:exists() then peel.entity:remove() end
end

local function lay(position, owner)
    local mine = {}
    for id, peel in pairs(peels) do
        if not peel.entity:exists() then
            peels[id] = nil
        elseif owner and peel.owner == owner.id then
            mine[#mine + 1] = id
        end
    end
    table.sort(mine, function(a, b) return peels[a].since < peels[b].since end)
    for i = 1, #mine - MOST + 1 do forget(mine[i]) end

    local entity = game.spawn { model = "assets/banana_trap.glb", position = { position.x, position.y + 0.06, position.z }, size = SIZE, color = "#e0b020", gravity = 1, lifetime = LIES }
    if entity then peels[entity.id] = { entity = entity, owner = owner and owner.id or 0, since = game.time() } end
end

game.on("ProjectileLanded", function(event)
    if event.weapon ~= WEAPON then return end
    event.cancel = true
    lay(event.position, event.player)
end)

local function spared(player, peel)
    if player.id == peel.owner then return game.time() - peel.since < CAREFUL end
    local owner = game.player(peel.owner)
    return owner and match.teams() == 2 and owner:team() == player:team() and match.setting("friendly_fire") == 0
end

game.on("EntityTouched", function(event)
    local player, entity = event.player, event.entity
    local peel = entity and peels[entity.id]
    if not peel or not player or not player:alive() or player:effect_left("slip") > 0 or spared(player, peel) then return end

    local way, place = player:velocity(), entity:position()
    local speed = math.sqrt(way.x * way.x + way.z * way.z)
    if speed < 1 then
        local look = player:look()
        way, speed = look, math.max(0.01, math.sqrt(look.x * look.x + look.z * look.z))
    end
    local x, z, fast = way.x / speed, way.z / speed, math.max(6.5, math.min(10, speed * 1.5))
    player:effect("slip", { seconds = SLIDES, label = "fun.slipped", icon = "ice", color = "#ffd633", grip = 0.03, speed = 0.1, jump = 0, unarmed = true, view = "drunk" })
    player:set_velocity { x = x * fast, y = 2.4, z = z * fast }
    game.sound("assets/slip.wav", place, 30)
    forget(entity.id)
    -- It flies off to the back.
    game.spawn { model = "assets/banana_trap.glb", position = { place.x, place.y + 0.15, place.z }, size = { 0.2, 0.1, 0.2 }, color = "#e0b020", velocity = { -x * 4, 5, -z * 4 }, gravity = 1, bounce = 0.3, lifetime = 2.5 }
    local owner = game.player(peel.owner)
    if owner and owner.id ~= player.id then owner:notice("fun.did_slip|" .. player:name()) end
end)

game.on("MatchStart", function()
    for id in pairs(peels) do forget(id) end
end)

-- The leaf blower moves them along, see leaf_blower.lua.
function blow_peels(from, look, range, narrow, speed)
    for _, peel in pairs(peels) do
        if peel.entity:exists() then
            local place = peel.entity:position()
            local x, y, z = place.x - from.x, place.y - from.y, place.z - from.z
            local distance = math.sqrt(x * x + y * y + z * z)
            if distance > 0.1 and distance < range and (x * look.x + y * look.y + z * look.z) / distance > narrow then
                local share = speed * (1 - 0.6 * distance / range) / distance
                peel.entity:set_velocity { x = x * share, y = 1.5, z = z * share }
            end
        end
    end
end
