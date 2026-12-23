-- Deathmatch for single players and for teams.
-- Whoever reaches the kill limit first wins. When time runs out, the best score wins.

local function leader()
    if match.teams() == 2 then
        local blue, red = match.team_score(1), match.team_score(2)
        if blue == red then return 0, blue end
        return blue > red and 1 or 2, math.max(blue, red)
    end

    local best, winner = -1, 0
    for _, player in ipairs(game.players()) do
        local kills = player:kills()
        if kills > best then
            best, winner = kills, player.id
        elseif kills == best then
            winner = 0 -- a tie so far
        end
    end
    return winner, best
end

local function finish()
    match.finish((leader()))
end

game.on("MatchStart", function()
    match.goal(match.setting("kill_limit"))
    match.phase("running", match.setting("time_limit"))
end)

game.on("PlayerDeath", function(event)
    local killer, victim = event.killer, event.victim
    if not killer or killer == victim then return end
    if match.teams() == 2 then
        if killer:team() == victim:team() then return end
        match.add_team_score(killer:team(), 1)
    end

    local limit = match.setting("kill_limit")
    local _, best = leader()
    if limit > 0 and best >= limit then finish() end
end)

game.on("PhaseEnded", function(event)
    if event.phase == "running" then finish() else match.restart() end
end)
