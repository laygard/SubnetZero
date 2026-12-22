-- Everybody can jump a second time in the air.
-- set_movement is known to the clients, so the jump feels immediate even with a slow connection.
game.on("PlayerSpawn", function(event)
    event.player:set_movement({ air_jumps = 1 })
end)
