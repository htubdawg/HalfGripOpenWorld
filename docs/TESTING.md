# Test checklist

Things only the game can show, still waiting for the owner's report. Turn on `TestMode`, `ShowCoords`, `Teleport` and `VerboseLog`,
then run the open items below. Numbers carry on from the archive: tests reported on or superseded move to
`docs/archive/TESTING_DONE.md` (same numbers). Add each new test at the end with the next number, and move a test there once the
owner has reported on it.
85. The traffic and the deer (`small-polish-branch`, 0.36.4, not released; the traffic's simulation is the same, the deer near each
   player go to it as bodies in the road through the room's inputs).
   - By a deer crossing on the highway or a lane, with traffic: cars slow and stop for deer stepping into the road (they see a deer up
     to about 4 s before it is in their lane), queue behind them and go on once they are over.
   - A car passing a deer in or at the edge of its way swerves round it (about a metre over, behind the deer) and back into line.
   - Now and then a car hits a deer that steps out too close: the deer is thrown and lies dead, the rest of the group bolts. The
     overlay's deer line counts them (`by the traffic here`).
   - Deer standing in the road bolt (over the road or back) when a traffic car comes at them; at night some freeze in the lights and
     the cars stop for them.
   - In a room: every player sees the same cars stop at the same places.
86. Broken guard rail in a room (`small-polish-branch`, 0.36.5, not released; everyone in the room needs 0.36.5).
   - Two players in a room, both on the highway by a stretch of guard rail. One hits it hard enough to tear a panel loose: the other
     sees the same panel fly off (thrown the way it went for the breaker) and the gap where it was; it can drive through the gap.
   - The other player away from it (out of sight): driving there later, the panel is gone, no debris.
   - A third player joins the room after a few panels are broken: those panels are gone for them too.
   - A scrape that only dents the rail stays a dent on that machine only (expected).
   - A traffic car (a physics car near a player) breaking a panel: broken for everyone too.
92. Season calendar (0.39.0). Start a solo race on December 1 with Season set to Auto. Check the Season line in LogOutput.log for the date and decorations on. Start another race with Off and check for decorations off. In a room, join from a machine whose local date differs from the host’s. Both logs should show the host’s race-start date, including for a late join after midnight. A joiner using ForceDecorations should see decorations on in their log even when the host uses Off.
93. Seasonal snowfall, deer coats and Christmas firs (0.40.0).
   - With Auto on December 1, look to the right of the store from the Shoopz spawn bays. Drive past the decorated fir and check the front row of bays and store entrance stay clear. Check the larger tree at the main market and the trees on the park lawns.
   - Cross 17:00 and 07:00 with the weather skip. The warm bulbs and star should light at dusk and go out in the morning. Drive far enough to shift the origin, then return and check the trunk still collides where the tree is drawn.
   - Start a race with Off, then another with ForceDecorations. Check the trees disappear and return. In a room, check once the guest has the host's date. With ForceWinter, look for snow showers and winter deer coats. With Off, check high-ground showers fall as rain.

94. Snow cover (0.41.0).
   - Use ForceWinter and start a race. Fields, park lawns and home roofs should carry snow, with roof tiles showing through lighter cover. Walls, windows, road signs and water retain their colours. Grass tufts should disappear.
   - Drive from the trunk onto a lane. The trunk starts mostly cleared. The lane is whiter and has less grip. During a snow shower the roads gain cover and their markings disappear. After the shower the trunk clears before the lane. Check tracks, drives, sidewalks and car parks too.
   - Look from a hill across the loaded tiles to the distant country and horizon. Start another race with Off, then ForceWinter again. The far terrain should change with the near terrain each time.
   - Join a room with a different local Season override and check your cover and grip follow your setting once the host date arrives.

95. Snow correction (0.41.1).
   - Compare the frame timings and FPS in the same place with Auto, then ForceWinter in a fresh race. Bare road slots now use the original materials. Snow stages use shared materials and tile history is sampled on workers.
   - ForceWinter should show ground and roof cover immediately and snow whenever a storm passes, including at sea level. Check the Season log for lying snow at least 0.78 and snow line -100.
   - Auto guarantees lying snow on every December date, and December showers fall as snow down to sea level. The Season log reports the drawn cover and snow line.

96. Snow surface follow-up.
   - In ForceWinter, inspect Shoopz, a public car park and the retail park. Follow the tyre pairs out of individual bays into the driving aisles and towards the road apron. Check joins, turns and parking lines from driving height. Repeat with Off in a fresh race.
   - Compare build `709f6e1` with this branch in the same place and settings. Record FPS and the ShowCoords frame timings while parked and while streaming tiles, in both dry and falling snow. Compare `snow surfaces`, `tiles made`, draw calls, and GPU and render thread times where available.
   - Cross from cleared into snowy road stretches during a shower, including tile seams and junctions. Check that shoulders whiten gradually, tyre ruts fill with accumulation, and snow clears after the shower.
   - Drive along snow-covered sidewalks, gravel verges and raised or lowered roadsides. Check the kerb and the change in height remain visible from the car.


97. Christmas rendering comparison (0.41.5).
   - In a snowy Open World race, enable Debug.ChristmasPerformanceTest. Stay parked for 20 seconds, then keep the car and camera still for 90 seconds. The log should contain nine completed `Christmas comparison` samples followed by completion.
   - The first sample uses the current frame limit. The next seven run uncapped, and the final sample uses the restored limit. Confirm restoration on completion, cancellation and scene change.
   - Original road, roof, sidewalk, verge and lot materials appear temporarily, followed by their current snowy materials. Falling snow and decorations are hidden in separate phases and return. Ground and horizon snow colours remain throughout.
   - Check normal samples before and after each isolated change for drift. Compare mean frame times and precipitation before assigning a cause. The final normal state should match current snow accumulation.
   - During each altered phase, cancel with the setting or move the camera. Rendering should return and the log should report cancellation. Turn the setting off and on to repeat. Check pause cancellation and scene change too.
   - In a fresh snowy race, drive or teleport into newly streamed tiles. Check that roads and roofs pick up their snow once the textures are ready. Inspect distant road markings and roof textures for flicker, and check that circuit sections change snow stage together. Check for gaps or flicker where roof and wall shadows meet, especially at low sun angles.

98. High-street lamp posts (0.42.0).
   - Drive along the high streets in a town and a village with ForceDecorations. Look for a green wreath with a red bow facing the street, red ribbon spiralling down the pole and a separate string of small bulbs. Check the posts stand on the sidewalk and leave entrances and junctions clear.
   - Cross 17:00 and 07:00 with the weather skip. The lantern and its string should glow at night. Start a fresh race with Off and check the posts and night lanterns stay while the wreaths, ribbons and strings disappear. In a room, check that the trim appears once the guest receives the host's in-season date.
   - Drive far enough to unload the lamp tiles and shift the origin. Return to check that each post and its collider reload once and stay aligned. During the Christmas performance comparison, the hidden-decorations phase should remove the trim and firs while the street lanterns stay visible.


99. Santa's nighttime flyover (`gpt-christmas-branch`).
   - For a quick check at any hour, set the debug config `SantaFlyoverTest = true`. Park on open ground and look ahead. The sleigh crosses from right to left about five seconds into each 20-second cycle. Turn the setting off to check the regular flight.
   - Set Season to Auto during December or ForceDecorations, park by the Shoopz pumps, and watch the sky clock reach 18:36. In solo you can use the weather debug controls to approach the window, then return to normal speed before the flyover starts.
   - From the driver's seat, listen for bells first, then look for the red nose, five galloping deer, the sleigh and its fading spark trail. The pass should be about 12 real seconds after 18:36. Try it in snowfall and check the bell volume against engine and weather sounds.
   - Watch a pass over Kingsbridge, Westhaven or a village. Check the nosebands, collars and rings follow the galloping deer and the reins stay attached. Watch from a moving car as the origin shifts, then skip the clock into the flight and check the runner sparks fill in behind the sleigh.
   - In a room, compare the same pass from two clients, including one that starts the race after dark, for agreement in position and timing. Verify the sleigh is absent outside 18:36–05:24 and with Season set to Off.

100. House decorations (`gpt-christmas-branch`).
     - With ForceDecorations, check that roughly four out of five houses have warm-white bulbs hanging from the eaves and a green wreath with a red bow centered on the front door. Check a terrace, a thatched cottage and a farmhouse. Shops, barns and sheds should be bare.
     - Cross 17:00 and 07:00 and check that the bulbs start and stop glowing. Drive far enough to unload the tiles and shift the origin, then return and check the same homes are decorated and the trim stays aligned.
     - Start a fresh race with Off and check that the trim is gone. In a room, check that an Auto guest sees the same homes decorated once the host's in-season date arrives. During the Christmas performance comparison, check that the house trim hides and returns with the other decorations.


101. Village firs, winter props and parking follow-ups.
     - In a December Auto race, visit a village church green. Check the trunk sits on the lawn with the boughs clear of doors, paths and passing traffic. Check the bulbs and star at night. Leave the tile radius and return after an origin shift to check the fir and collider reload together. Repeat in July with ForceDecorations.
     - Compare the same pines in ForceWinter and Off. Check that their silhouettes, needles and trunks line up. Look for snow on the boughs and bark showing through. The game log reports the number of prepared winter textures.
     - Drive into snowmen at homes, on park lawns and beside the Shoopz store. Check that each makes solid contact and breaks in a flurry like the snow knocked from a pine. Circle nearby to confirm the snowman stays broken. Drive more than 160 game units away and return to confirm it rebuilds. Repeat after streaming the tile out and back in.
     - At Shoopz, a public car park, a shop and a retail lot, check there is one rounded pile clear of entrances, aisles and marked bays. Where snow extends beyond the lot, check that it rests on unused grass. Check that tight sites have shorter, lower piles. In snowfall that deepens the lot cover, compare pile heights. Approach a pile from two or more tiles away and drive against its edge. Repeat after the cover changes to check that the collider follows the visible shape.
     - Follow the varying tyre tracks and look for occasional diagonal cuts across open pavement. Drive into Shoopz via its entrance and out via its exit in ForceWinter and Off. Check that the paving joins the road and lot smoothly and the arrows are readable from the car.
     - In a room, check that joining during December Auto brings in the seasonal props after receiving the host's date. Compare trunks on a tile loaded before the date and on a tile loaded afterward. Strike a snowy pine and break a bench and a mailbox with both players nearby, then check that each effect lands on the same object. Repeat with one player set to Off to check that the trunks and breakable props still line up while the winter effects follow the local setting.

102. Winter lakes and park ponds.
     - In ForceWinter, approach a lake from beyond the loaded tiles and check its ice colour in the far view. Drive onto the lake and a park pond. Check that the ice supports the car and reduces tyre grip. Stop on the ice for several seconds and check that the car stays in place without a reset. Cross a lake tile boundary and check for seams in the surface or grip. Repeat after streaming away and returning.
     - In Off, check that lakes and ponds are open water. In a winter Auto room, check that an Auto guest gets the same ice after receiving the host's date. Check that rivers and the bay stay open in winter, including where a river meets a lake.

103. Gameplay follow-ups (0.43.5).
     - Drive toward a herd across a field, then shoot a deer in a separate encounter. Check that the remaining deer promptly run away from the threat. In a room, try the shot from a guest while an alert is still being shared.
     - Strike a deer just below 20 mph on level ground. It should go airborne, land, get up and run from where it landed. Check that a hit above the threshold is fatal. In a room running the same build, compare the impact and recovery across clients.
     - Drive past both ends of a bridge on a road that allows kerb parking. Check that parked cars leave the deck and approaches clear and still use eligible stretches farther away.
     - Break a park bench and a mailbox. Check for contact at the bench seat and the mailbox post and look from below while each is tumbling. Leave the tile and return to check both come back intact.

104. Truck cornering (0.43.6).
     - Follow a physics tractor trailer through the curve near the east end of the highway in both directions with the road clear ahead. Check that it maintains highway pace on the approach and only eases off for sustained curvature. Watch for sudden braking at lane seams or once it has left the bend.
     - Watch the inside tyres, both body angles and the kingpin through the same bend. Check for sustained wheel lift or sudden roll and verify both units stay upright. Repeat as the truck first becomes a physics rig on the bend.
     - Check that trucks still yield or brake for traffic and obstacles. A hard impact should still be able to jackknife, roll or separate the rig.

105. Traffic handoffs (0.43.7).
     - Follow the highway in both directions and watch tractor trailers as distant traffic comes into view. Check that trailers stay in their lane through the junction and following cars wait clear of their tails.
     - Watch both lanes between closely spaced highway junctions during a red light. Check that the queue uses both lanes and clears on subsequent greens. Check that parked cars still leave bridge decks and approaches clear.
     - With both clients on 0.43.7, approach the same moving traffic from different directions. Check that stand-ins follow the cars smoothly and that the driver can still take over a nearby body.
