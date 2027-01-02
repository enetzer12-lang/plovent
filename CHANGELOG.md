# Changelog

The format follows [Keep a Changelog](https://keepachangelog.com/), and versions follow [SemVer](https://semver.org/).

## [Unreleased]

## [0.5.0] - 2027-01-01

Choose your weapons, meet three new creatures, and compete with others online.

### Added

- A main menu when the game starts. Free Roam opens the city. Multiplayer asks for the address and password of a server, and says why if it cannot connect. The Esc menu leads back to it.
- Players can fight each other online. A strike takes 20 to 50 health, depending on your speed, and throws the other player away. A dart takes 6. After a knockout you have 2 seconds of peace.
- Loadouts, in the main menu and the Esc menu. Choose what you strike with (twin blades, lance or maul), what you shoot with (darts, heavy bolt or scatter) and up to two perks. Every perk also costs you something. A new choice applies when you respawn.
- You can see what weapons hit. A strike shows its whole reach while it can hit, and every shot shows its way and where it ended. Blue missed, gold hit.
- Three new kinds of creatures, two of each. The Kilnhorn charges down the street and only opens its core afterwards. The Wickstrider falls when both its knees burst. The Gloamdrift floats above the streets and lights its lanterns again if you are too slow.
- The name of a creature above its health bars.
- Online matches for two or more players. Hold the lit tower, kill creatures, above all the marked one, and knock out other players. The first to 1500 points wins, or whoever has the most after 10 minutes. Tab shows everyone's points.
- A short booster dash to the side: Q for left and E for right, on the ground, in the air or on a line. It moves you about 7 m and keeps your momentum. The bar under the crosshair shows when the next one is ready, after a second.

### Changed

- The city has eight creatures instead of five, and only two of them are lanternbacks.
- If you joined from the main menu and the connection ends, you return there instead of continuing alone.

## [0.4.0] - 2027-01-01

A clearer screen: less text while you play, and everything else behind Esc.

### Changed

- The controls moved to the Esc menu, and so did playing online.
- Your health stays in the lower left, with your darts below it. Three small bars show how much each ember of your opponent has left, and arrows warn of attacks from outside the screen.

## [0.3.0] - 2027-01-01

Now there is something to fight, alone or with up to 7 others.

### Added

- Lanternbacks: five giant creatures that walk the streets of Borgo and hunt you. Press F to burst their glowing embers. They snap, stomp, shoot bolts and shake you off, and every ember you burst takes one of these abilities away. Online, everyone fights the same five together.
- Darts: click the left mouse button to shoot weak points from up to 60 m away. You have 12, and landing a strike on an ember refills them.
- Two short blades that the courier draws for each strike.
- Online play for up to 8 people in Borgo. Press Esc, then enter the address and password of a server.

### Changed

- You swing on one grapple line, with the right mouse button. The left button shoots.

## [0.2.0] - 2027-01-01

The courier now moves like a person. The controls and the city are the same as in 0.1.0.

### Changed

- The courier moves like a person: feet stay planted in a run, and jumping, falling, landing, sliding, swinging, reeling in and hanging on a wall each look different.

## [0.1.0] - 2027-01-01

The first version to share: a single-player movement prototype, without creatures or goals yet.

### Added

- Borgo, a 500 m city and valley to cross by running, jumping and swinging on two grapple lines. The controls are on the screen.
- One `Plovent.exe` that contains the whole game and updates itself.
