# Crownless: Game Design Document

As of version 1.1. What was built and measured for each version is recorded in the [development log](DEVLOG.md).

Points marked **(proposal)** are suggestions that can change at any time. Everything else has been decided. All numbers are starting values to try out.

## 1. Summary

A medieval building game in pixel art, inspired by the look of WorldBox. You start as the leader of a handful of people, persuade wanderers and the homeless to join your village and bring them through the winter. Around you lives an open world of villages, towns and kingdoms that pursue goals of their own. You can submit to them, rebel against them or become king yourself.

**The common thread:** campfire → village → vassal or independent town → own kingdom → ruler over all realms

### Guiding principles

1. **The world lives without you.** This is the focus of the game. AI villages follow the same rules as yours.
2. **People matter.** Residents have names, families and needs. Death is final.
3. **Winter sets the pace.** Summer is for stocking up, winter shows whether it was enough.
4. **There is always more than one way.** Trade, diplomacy and war are equally valid.

## 2. Key facts

| Topic | Decision |
|---|---|
| Role | Free camera plus a leader figure of your own |
| Time | Real time with pause and fast forward (1x, 2x, 5x) |
| Game year | About 20 minutes at 1x, so about 5 minutes per season |
| Opponents | AI, single player |
| World | One seamless map, randomly generated at first, hand-made ones later |
| Size of a place | 500 and more residents as a long-term goal |
| Setting | Middle Ages without fantasy creatures |
| End | Victory goals, then endless play |
| Technology | Godot 4.8 with C# and .NET 10, Windows |
| Graphics | 16x16 pixel art similar to WorldBox, created with PixelLab |
| Languages | English and German, switchable in the game |
| Legal | GDPR-compliant, all content free to use |

## 3. Leader and dynasty

- The leader walks across the map as a figure. They recruit, negotiate and can die.
- When they die, a child or an appointed successor takes over.
- **Without an heir the game is lost.**
- (proposal) At the start you have no children. You can therefore appoint a companion as successor from the beginning, otherwise an early death would end the game at once.
- (proposal) Values of the leader: charisma (persuading, negotiating), leadership (morale of the troops), administration (efficiency in the village).

### Reputation

Reputation connects almost all systems:

- It rises through kept promises, well-fed residents and help for others.
- It drops through broken promises, deaths by starvation and tributes that are too harsh.
- It affects persuasion, trade prices, loyalty and the willingness of other villages to submit voluntarily.

## 4. Residents

### New residents

1. **Persuading (from the start):** The leader talks to wanderers and the homeless. The conversation reveals what the person needs, for example food, a house, protection, gold or work, and you make an offer. Charisma and reputation determine the chance of success.
2. **Promises:** An offer can be a commitment for later, such as "a house before winter". If it is broken, reputation and contentment drop, and the person may leave.
3. **Births:** Couples with a house and enough food have children.

### What a resident consists of

- Name, age, family
- Hunger, warmth, health, contentment
- One or two traits, for example diligent, brave, greedy or sickly
- Experience in the current profession

### Ageing (proposal)

At 20 minutes per year a child would only be grown up after 16 years, which is more than 5 hours at 1x. Proposal: people age two years per game year. A child is then grown up after 8 game years, about 2 hours 40 minutes at 1x or a good 30 minutes at 5x.

### Professions

Buildings offer jobs, and free residents fill them automatically. You set the priorities.

| Profession | Workplace | Task |
|---|---|---|
| Farmer | Farm, pasture | Grain, animals, wool |
| Builder | Builder's hut | Erect and repair buildings |
| Woodcutter, charcoal burner | Woodcutter, charcoal kiln | Wood, charcoal |
| Hunter | Hunter's lodge | Meat, leather |
| Miner | Quarry, mine | Stone, coal, iron ore, gold |
| Craftsperson | Bakery, smithy, weaving mill | Bread, tools, weapons, clothing |
| Soldier | Barracks | Swordsman, archer |

## 5. Resources and production

Short chains with one or two intermediate steps at most.

| Resource | Origin | Use |
|---|---|---|
| Gold coins | Trade, tribute, gold deposits | Currency, pay, offers |
| Wood | Trees | Buildings, bows, charcoal |
| Stone | Quarry, mountains | Better buildings, walls |
| Coal | Charcoal kiln (from wood) or deposits | Heating, smithing |
| Iron | Mine | Tools, weapons |
| Grain | Farm | Bread |
| Animals | Hunting, pasture | Meat, leather, wool |
| Clothing | Wool or leather | Protection from the cold, trade |
| Luxury goods | Salt, wine, gemstones | Trade, contentment, gifts |

**Production chains**

- Wood → coal
- Grain → bread
- Iron + coal → tools or sword
- Wood + leather → bow and light armour (proposal)
- Wool or leather → clothing

## 6. Seasons and biomes

- **Spring:** Sowing, many wanderers on the road
- **Summer:** Growth, the best time to build, trade and fight
- **Autumn:** Harvest and stocking up
- **Winter:** Nothing grows and a lot of heating is needed. Without coal residents freeze to death.

| Biome | Difficulty | Advantages | Disadvantages |
|---|---|---|---|
| Grassland and forest | Easy | Fertile soil, wood, game | Many neighbours who want to have it |
| Mountains | Medium | Iron, stone, coal, easy to defend | Little farmland |
| Snow and tundra | Hard | Fur animals, rare deposits | High heating needs, hardly any harvest |
| Desert | Hard | Gold, salt, rich trade routes | Little water and wood |

(proposal) In the desert, drought replaces the harsh winter as the greatest danger, so that every biome plays differently.

## 7. Combat

- You command **squads** with orders such as attack, hold and retreat. The soldiers fight on their own. You can plan calmly while the game is paused.
- **Militia:** Residents are called up in an emergency. They fight poorly, and their work is left undone.
- **Professional soldiers:** Strong, but they constantly cost pay and food.
- Types of troops at the start:
  - **Swordsmen:** tough in close combat, need iron
  - **Archers:** damage from a distance, vulnerable in close combat
- (proposal) Morale: squads with heavy losses flee instead of fighting to the last. This keeps permanent losses fair.
- The fallen are dead for good, families mourn, and contentment drops.

### Dangers

- **Bandits** raid villages and trade routes and have camps of their own. (proposal) With a good reputation they can be recruited.
- **Wild animals** such as wolves and bears, depending on the biome
- **Disease and disasters:** epidemics, fire, drought, snowstorms

## 8. Kingdoms and politics

### Structure

A kingdom consists of a capital and subjugated villages or towns. The capital pays no tribute.

### Submission

- **By conquest:** after a military defeat. Loyalty starts low.
- **By consent:** through reputation, a promise of protection or gifts. Loyalty starts higher.

### Captives

- After a victory you can hold wounded enemies for a limited time and then release them, return them for ransom or persuade them to stay.
- There is no forced labour.

### Tribute

- The ruler freely chooses the mix and amount of **gold, troops and resources**.
- High tribute lowers loyalty.
- Low loyalty leads to refused payments, then to revolts.

### You as a vassal

Your village can be subjugated too, voluntarily or after a defeat. You pay tribute and receive protection. Later you can rebel or found a kingdom of your own.

### AI kingdoms

- They wage wars, found villages, form alliances and can fall apart.
- They develop **slowly** so that you have time to build up at the start.
- All villages are free at the beginning. The first kingdoms emerge from about the third year.
- (proposal) No kingdom attacks your village in the first two game years. Bandits and animals remain dangerous.

## 9. Victory goals

1. **Own kingdom:** Your place is a capital with several vassals. (at least 3, and no lord above you)
2. **Richest town:** Your place is the wealthiest in the world. (at three new years in a row)
3. **Unite all realms:** You have your own kingdom, there is no other one, and every inhabited village is your vassal or ally.

You may continue playing after every victory.

## 10. Technology

- **Separate simulation and presentation.** The rules of the game are pure C# without any dependency on Godot, Godot only displays them. This allows automatic tests of the rules and lets the world run at high speed for checks.
- **Fixed simulation tick.** Fast forward means more ticks per second, not bigger time steps.
- **Levels of detail.** Your own village is simulated per person, distant places as a summary of population, supplies and mood.
- **Reproducible random numbers.** The same seed gives the same world, and loaded games continue in exactly the same way.
- **Saving and loading from the start,** because it is hard to add later. Every version loads the save games of all earlier ones.
- **Values in data files (proposal).** Buildings, resources and professions could move from the code to data files so that values can be changed without touching the code.

### Graphics

- **Fixed size: 16x16 pixels** for ground tiles and figures. Larger buildings cover several tiles.
- Figures and buildings are created with PixelLab. In a test, 16x16 was easy to recognise and closer to WorldBox than 32x32.
- Ground, plants, small animals and the interface are drawn by the game itself.
- (proposal) Professions are recognisable by headgear and one strong colour, because there is hardly any room for details.
- (proposal) Weapons and tools are small images of their own, placed over the figure.
- (proposal) Troops are recoloured according to their kingdom.

## 11. Privacy and licences

**Fixed requirement:** The game has to comply with the GDPR, and everything in it has to be free to use. The following rules implement this.

### GDPR

- The game runs entirely offline and collects **no personal data**.
- No user account, no advertising, no tracking, no telemetry.
- Save games and settings stay on the player's computer.
- Error reports are only stored locally and never sent automatically.
- Names of residents and places are made up. Real people do not appear.
- No photos or data of real people are entered into AI tools such as PixelLab.
- Privacy is reviewed again before any online feature (multiplayer, leaderboard, cloud saves) and before a release. Shops and websites may need a privacy policy of their own.

### Licences

"Free to use" means: usable for free or for a one-time payment, even in a game that is sold, without recurring fees or revenue share.

| Area | Allowed | Not allowed |
|---|---|---|
| Graphics, music, sounds | CC0, public domain, self-made | Private use only (NC), share-alike (SA), unclear origin |
| Fonts | CC0, OFL | Private use only |
| Code and libraries | MIT, BSD, Apache 2.0 | GPL, paid runtime licences |
| AI graphics | The provider permits commercial use in writing | Unclear terms, imitation of other brands or games |

- Packs that require attribution (CC-BY) only as an exception and with an entry in the credits.
- Free licences have obligations too: Godot is under the MIT licence, whose text has to be included with the game.
- Every third-party file is entered in [ASSETS.md](ASSETS.md) with source, author, licence and date **before** it is used.
- WorldBox is only a model for the style. Graphics, name and logo are not adopted.
- **Settled on 2026-12-30:** PixelLab permits commercial use of the generated images. Details are in [ASSETS.md](ASSETS.md).

## 12. Roadmap

| Version | Content | Status |
|---|---|---|
| 0.1 | Village and winter | done on 2026-12-30 |
| 0.2 | Combat and dangers | done on 2026-12-30 |
| 0.3 | Neighbours and trade | done on 2026-12-30 |
| 0.4 | Lords and vassals | done on 2026-12-31 |
| 0.5 | Alliances, wars between AI kingdoms, kingdoms falling apart, newly founded villages | done on 2026-12-31 |
| 0.6 | Births, families, dynasty, diseases and disasters, starting in snow or desert | done on 2026-12-31 |
| 1.0 | Victory goals, large towns, balancing, sound, menus | done on 2026-12-31 |
| 1.1 | Livelier world, new interface | done on 2027-01-01 |
| Later | Hand-made maps, more types of troops, possibly multiplayer | open |

### Version 0.1: Village and winter

**Goal:** Find out whether the core is fun.

Included:

- Random map with the grassland and forest biome
- Camera, pause, fast forward, seasons
- Leader figure, wanderers, persuading with needs and promises
- Residents with hunger, warmth and contentment
- Wood, coal, grain, bread, meat
- Buildings: village square, hut, storage, builder's hut, woodcutter, charcoal kiln, farm, bakery, hunter's lodge
- Saving and loading

Not included: combat, AI villages, kingdoms, trade, births, other biomes.

**Done when:** You start with 3 companions, grow to at least 10 residents and can survive the first winter or fail at it.

### Version 0.2: Combat and dangers

**Goal:** Having supplies is no longer enough, you also have to protect them. This also adds tension to very small villages, which survived version 0.1 almost without risk.

Included:

- Rocks and iron ore on the existing map, quarry, mine and smithy
- Tools, swords and bows
- Wolves and bears
- Militia, swordsmen and archers in squads
- Bandits with camps of their own
- The wish for protection when persuading
- The leader's leadership value

Not included: AI villages, trade, kingdoms, walls, clothing, other biomes.

**Done when:** You can repel a bandit raid with militia or soldiers and then destroy their camp, or your village falls apart because of it.

**Rules (all proposals)**

- **Grace period:** Wolves come from the first winter on, bandits only from the second year.
- **Strength of the raids:** It depends on supplies and population. Rich villages without protection are a worthwhile target. One more bandit comes every year. Some of the beaten raiders give up, so the camp is weakly manned for a few days after a repelled raid.
- **What bandits want:** They plunder the storage and then leave. They only kill those who resist or stand in their way.
- **Fighting is not the only way:** You can hand over supplies to the bandits or recruit them from a reputation of 60. With every payment they demand more the next time. They raid nobody in winter.
- **Pay:** Gold only arrives with trade in 0.3. Until then professional soldiers eat twice as much and do not work.
- **Bows** only need wood. Leather and armour come later.
- **Tools** make workers faster and wear out. This makes iron worthwhile in peacetime too.
- **The leader** fights along and strengthens morale nearby, but may die doing so.
- **The wounded** neither fight nor work until they have recovered.
- **Save games from 0.1** can still be loaded. Rocks and iron are added on free land.

### Version 0.3: Neighbours and trade

**Goal:** You are no longer alone. No village has everything, so it pays to know the neighbours.

Included:

- A world four times as large with all four biomes
- Neighbouring villages that grow, starve, trade and disappear without you
- Gold, salt and clothing as new goods
- Travelling merchants, a trading post and caravans of your own
- Pay in gold, tribute to bandits in gold and the wish for gold when persuading
- Bandits that also raid caravans and neighbours

Not included: war against villages, kingdoms and tribute (0.4), newly founded villages (0.5), starting in snow or desert and drought (0.6), a weaving mill, walls.

**Done when:** You earn gold with your own goods, use it to buy something from a neighbour that you do not have at home, and the neighbours change over five years without your involvement.

**Rules (all proposals)**

- **Map:** 512x512 instead of 256x256 tiles. You still start in the middle in grassland and forest, with the other biomes around it. An overview map shows the whole world. Snow lies in the north, desert in the south, mountains in the east or west depending on the world.
- **Rules of the biomes:** Grain grows only in grassland. Snow, scree and desert sand slow people down, rock faces block the way. The mountains have especially much iron and stone, gold is found only in the desert.
- **Biomes drive trade:** Every biome has plenty of something and lacks something else.

| Biome | Sells | Needs |
|---|---|---|
| Grassland and forest | Wood, grain, bread | Tools, salt |
| Mountains | Stone, iron, tools | Grain, meat |
| Snow | Meat, clothing | Bread, coal |
| Desert | Gold, salt | Wood, bread, clothing |

- **Neighbouring villages:** Five to seven villages with 10 to 60 residents, at least one in every biome. The nearest is about two days' march away.
- **How neighbours are calculated:** Once a day as a summary of residents, supplies and mood, not per person. Consumption and harvest use the same numbers as yours. They grow slowly. People and houses on the map show the state of the village.
- **Refugees:** When a neighbouring village starves, people leave. Some of them come to you as wanderers.
- **Prices:** Every good has a base price. Scarcity in the village at most doubles it, abundance at most halves it. Your reputation changes the price by up to 10%. Selling always brings a little less than buying costs.
- **Merchants:** From spring to autumn one comes to the campfire now and then. This lets you trade even without a trading post.
- **Caravans:** The trading post sends out your own residents with goods. They are missing at work until they return. A squad can escort them. No caravan sets out in winter.
- **Learning prices:** The villages are visible on the map from the start, their prices only after the first visit. Afterwards the state of the last visit applies.
- **Relationship:** Every village remembers how you treat it. Trade and help improve the relationship. From 0.4 on it helps decide who joins you voluntarily.
- **Pay:** A professional soldier costs one gold per day and then eats normally. Without gold they eat twice as much, as before.
- **Clothing** keeps people warm in winter and wears out. **Salt** raises contentment.
- **Save games from 0.1 and 0.2** can still be loaded. They keep their small map and get up to two neighbouring villages on free land.

**Base prices in gold (starting values)**

| Good | Price | Good | Price |
|---|---|---|---|
| Wood, coal | 1 | Tools, bow | 8 |
| Grain, bread, meat | 1 | Sword | 14 |
| Stone | 2 | Salt | 5 |
| Iron | 3 | Clothing | 10 |

### Version 0.4: Lords and vassals

**Goal:** Neighbours become subjects, temporary allies or your lords. For the first time you can found a kingdom, and for the first time someone can take away your freedom.

Included:

- Campaigns: squads march to foreign villages with provisions
- Visible battles for villages, yours and others
- Submission by victory or by consent
- Tribute in gold, goods and troops, plus loyalty and revolts
- Captives you can release, return for ransom or persuade
- One or two AI kingdoms that emerge over time
- Your village as a vassal, with the way back to freedom
- Limited game, so that farms are worthwhile

Not included: alliances, wars between AI kingdoms, kingdoms falling apart and newly founded villages (all 0.5), families and diseases (0.6), walls and siege engines, victory goals (1.0).

**Done when:** You can subjugate one village by victory and one by consent and receive tribute, a squeezed vassal rises up, an AI kingdom emerges without your involvement, and you can become a vassal yourself and free yourself again.

**Decided** (2026-12-30)

- **Start of the world:** All villages start out free. Kingdoms emerge slowly, and you can be faster.
- **Combat:** Your battles take place on the map, as attacker and as defender. Battles between two AI villages are only calculated.
- **Captives:** Only defeated fighters and only for a limited time. No forced labour.
- **Scope:** 0.4 brings submission and vassals. Alliances, AI wars and new villages come in 0.5.

**Rules (all proposals)**

- **Campaign:** You choose destination and squads. Provisions for the way there and back come from storage, and people make their own fire on the road. Once at the village, the squads take your orders again. No campaign sets out in winter.
- **Defenders:** One in four residents fights, as in raids on neighbours. Swords and bows in storage make them stronger. A village of 30 residents therefore musters about seven people. Weapons you sell may face you later.
- **Victory:** A village surrenders when most defenders are wounded, have fled or have fallen. You then choose: subjugate, plunder or leave. The unarmed are never attacked.
- **Consequences of an attack:** Your reputation drops, and the relationship with all other villages suffers. Plundering does more harm than subjugating.
- **Consent:** The leader travels there and negotiates, similar to persuading. What counts is relationship, reputation, your relative strength and whether the village currently needs protection or food. You see the chance beforehand.
- **Tribute:** You set gold, goods and troops separately for each vassal. It is paid at the start of spring, summer and autumn. The panel shows beforehand how loyalty will develop.
- **Troops as tribute:** The vassal sends a small squad that eats with you and follows your orders. It resents losses.
- **Loyalty:** From 0 to 100. It starts at 30 after a victory and at 60 after consent. High tribute, famine and unpunished raids lower it. Mild tribute, gifts and protection raise it. Below 25 tribute is not paid, below 10 a revolt looms.
- **Protection:** You can station squads with a vassal. They fight against bandits and foreign armies there and lower the risk of a revolt.
- **Captives:** After a victory you can hold wounded enemies for at most ten days. They eat with you. Releasing raises reputation, ransom brings gold, persuading is harder than with wanderers. Your own people can be captured too and can be ransomed.
- **Grace period:** In the first two years no village attacks another one, including yours. Bandits and animals remain dangerous.
- **AI kingdoms:** From the third year on the strongest village tries to subjugate weaker ones nearby. There are at most two AI kingdoms with at most three vassals each, and at least one village stays free for now. AI kingdoms follow the same rules for tribute, loyalty and revolts.
- **Threats against you:** First an envoy comes with a demand. You can accept, refuse or buy time with a gift. A few days after a refusal a visible army sets out. Its strength is fixed beforehand and shown.
- **Defeat:** It does not end the game as long as you have an heir. You lose part of your supplies and become a vassal.
- **As a vassal:** You pay tribute and receive help against bandits in return. You keep leading your village as before. You become free by paying ransom, by a revolt or when your lord becomes too weak.
- **Your realm:** With the first vassal your village becomes a capital and gets a name and a colour. The overview map shows who belongs to whom.
- **Game:** Every area feeds only a limited number of people, as with the neighbours. Larger villages need farms or trade.
- **Save games from 0.1 on** can still be loaded. All villages are free there at first, and the grace period lasts at least one year after loading.

**Greatest risk:** An AI kingdom that overruns you early spoils the fun, and one that never comes makes 0.4 pointless. That is why step 5 already measured how often the test player is attacked and whether it can hold out with sensible preparation.

### Version 0.5: Wars and alliances

**Goal:** The world keeps moving. Kingdoms fight each other, fall apart and make room for new villages, and you no longer stand alone.

Included:

- Wars between AI kingdoms, with armies that march visibly across the map
- Rulers who age and die, and kingdoms that break apart afterwards
- New villages founded by emigrants, and daughter villages of your own
- Alliances with a duty to help on both sides

Not included: families and heirs of the rulers (0.6), more types of troops, walls and siege engines, victory goals (1.0).

**Done when:** Two AI kingdoms fight a war without your involvement and villages change hands, a kingdom falls apart after the death of its ruler, a new village appears, you found a village yourself, and an ally helps you in a battle and calls for your help in return.

**Decided** (2026-12-31)

- **Wars:** Armies of the AI kingdoms march visibly on the map and the overview map. The battles between them are still only calculated.
- **Alliances:** The duty to help applies to both sides. Allies help you against attacks and call for your help too. If you let them down, reputation and alliance suffer.
- **New villages:** You can found villages too. A daughter village leads itself and starts as a loyal vassal.
- **Collapse:** Rulers age and die. Afterwards the vassals waver, and a weak kingdom can break apart.

**Rules (all proposals)**

- **Declaring war:** Only a kingdom that is about as strong as its opponent starts a war, never in the first two years. Afterwards there is a truce of at least a year.
- **Course of a war:** Both sides send armies against the villages of the other. A defeated village changes its lord, or becomes free if the victor already has three vassals. If the capital falls, so does the kingdom. A kingdom without any vassals left keeps fighting until there is peace.
- **Weariness:** Time and defeats wear both sides down, and the vassals become unhappy. When one side has had enough, there is peace. The loser pays gold.
- **An opportunity for you:** A kingdom at war leaves you alone, and its fighters are missing at home while an army is on the road.
- **Rulers:** Every kingdom has a ruler with name and age. After a death loyalty drops, more so under a greedy ruler. Vassals who are already unhappy leave at once, and so do wavering ones who are as strong as the capital. The heir bears you no grudge.
- **New villages:** When a village is full and doing well, a group sets out and founds a new one or settles an abandoned ruin. There are at most ten villages. Emigrants stop at eight, so there is room for your own.
- **Your daughter village:** You send settlers with supplies to a place you choose. They are missing at home, and the new village needs protection at first.
- **Offering an alliance:** The leader negotiates at the village fire, as for a submission. Good relations, a common enemy and trade help. An alliance lasts until one side breaks it.
- **Duty to help:** When an army or bandits threaten you, allies send fighters who follow your orders. When an ally is attacked, a messenger asks you for help, and you have a few days to send a squad or refuse.
- **Save games from 0.1 on** can still be loaded.

**Build steps**

1. Wars between AI kingdoms: declaration, visible armies, villages changing hands, weariness and peace (done on 2026-12-31)
2. Rulers and collapse: name, age and death, wavering vassals, kingdoms breaking apart (done on 2026-12-31)
3. New villages: emigrants and resettled ruins, daughter villages of your own (done on 2026-12-31)
4. Alliances: negotiating, help in both directions, breaking an alliance, kingdoms allying against a stronger one (done on 2026-12-31)
5. Fine-tuning: measuring how the world develops over twelve years, checking performance with ten villages (done on 2026-12-31)

**Greatest risk:** Too many wars bleed the villages dry, too few leave the world as rigid as before. That is why step 1 already measures how often villages change hands and how many people live in the world after twelve years.

**New graphics:** None are strictly needed. Portraits of king and queen from the list for 0.4 would fit step 2.

### Version 0.6: Families and disasters

**Goal:** Your village becomes a home over generations, and it has to prepare for more than winter and enemies.

Included:

- Weddings, births, children who grow up, old age, and mourning within the family
- A ruling family whose children inherit the leadership, and heirs for foreign rulers
- Administration as the third skill of a leader
- Epidemics with a healer, fires with wells, droughts and snowstorms
- Starting in snow or desert

Not included: victory goals, main menu and sound (1.0), illness and disasters in foreign villages, earthquakes and floods.

**Done when:** A child born in your village takes over the leadership, an epidemic and a fire end better in a prepared village than in an unprepared one, and you survive the first years in snow and in the desert.

**Decided** (2026-12-31, by Claude, open to change)

- **Weddings:** Residents marry on their own. Only the leader's marriage is up to you, because it decides who inherits.
- **Growth:** Children are only born when there is a free bed and food for 15 days. You decide through housing and storage whether the village grows.
- **Disasters** can be switched off when founding a village. They never come in the first year, epidemics not before the third.
- **Preparation helps:** There is a building against every disaster, and all of them cost only wood.

**Rules (all proposals)**

- **Children:** They are born to married couples, eat half and neither work nor fight. Nobody attacks them. At 16, after eight game years, they are grown up. Skills and one trait often come from the parents.
- **Old age:** From 58 on, dying within a year becomes 3% more likely with every year of age.
- **Succession:** An appointed successor comes first, then the eldest grown child, other relatives of the ruling family and finally the partner. Without any of them the game is lost.
- **A stranger on the throne:** Whoever is not family starts a new dynasty and loses 15 loyalty with every vassal.
- **The leader's wedding:** It costs 10 meals and lifts everyone's mood by 10. The partner has to be content.
- **Administration:** Every point above or below 5 makes all work 2% faster or slower.
- **Foreign heirs:** If a grown child follows a ruler, the vassals waver by 8 instead of 15.
- **Epidemics:** The ill rest by the fire and lose health for three to seven days, children, old and sickly people more than others. Afterwards they are immune for three years. A healer walks from patient to patient and shortens the illness. The wounded are cared for too.
- **Fire:** Kilns, bakeries and smithies burn more easily, as does everything in summer. Up to ten people run to help. A saved building is undamaged, otherwise it burns down and sparks spread to the neighbours. A well nearby doubles the effect of the water.
- **Drought:** A dry summer takes 30% of the harvest unless a well is within 12 tiles. In the desert people also need more food without a well.
- **Snowstorm:** For two days it cools down twice as fast and the fire burns twice the coal. It is announced a day before.
- **Snow:** Fields yield 60%, the winter needs 40% more coal and storms are frequent. Hunters sometimes bring fur, which becomes clothing.
- **Desert:** No winter fire. Fields yield 40%, with a well 60%, every second summer is dry, and wood is scarce. The village starts with more wood and finds salt when breaking stone.
- **Save games from 0.1 on** can still be loaded. Everyone in them is single, and the leader founds a family.

**Build steps**

1. Weddings, births, growing up, old age, ruling family and administration (done on 2026-12-31)
2. Epidemics, healer, fires, wells, droughts and snowstorms (done on 2026-12-31)
3. Starting in snow or desert, with a choice before every new world (done on 2026-12-31)
4. Fine-tuning: measuring whole games in all three homelands, checking performance (done on 2026-12-31)

**Greatest risk:** Disasters that kill a village without a way out. That is why whole games were measured with and without them, and with a prepared and an unprepared player.

**New graphics:** Well, healer, flames, snow and the sign of illness are drawn by the game. Children are the adult figures at a smaller size.

### Version 1.0: The whole game

**Goal:** The game has something to strive for, holds up when the village becomes a town, and feels finished from the first menu to the victory.

Included:

- The three victory goals of section 9, with progress at any time and endless play afterwards
- Buildings for large towns: townhouse, pasture, weaver, chapel, watchtower and wall
- Main menu, menu during the game, save slots, automatic saves, settings and licences
- Music and sounds
- Balancing in whole games

Not included: hand-made maps, more types of troops, siege engines, multiplayer (later), a published build for download.

**Done when:** You can start the game without any options, win it in more than one way, save and come back later, and a town of 500 people runs smoothly.

**Decided** (2026-12-31, by Claude, open to change)

- **Victory does not end the game.** Every goal is celebrated once, and you may go for the others.
- **Allies count for uniting the realms.** Otherwise the goal would force you to break alliances.
- **Wool is a new good** instead of clothing straight from the pasture. This keeps the chain visible, and wool can be sold.
- **Music and sounds are created by the game.** Nothing has to be downloaded, licensed or credited.
- **The game saves by itself** at the start of every season and when you leave, in a place of its own. It never overwrites your slots.

**Rules (all proposals)**

- **Own kingdom:** Three vassals and no lord.
- **Richest town:** At three new years in a row your goods are worth more than those of any other village, and at least 1500 gold.
- **Townhouse:** Housing for 8 for 15 wood and 20 stone. Like chapel and watchtower it does not burn.
- **Wool:** Sheep around the pasture are shorn from spring to autumn. A weaver turns 2 wool into 1 piece of clothing.
- **Chapel:** Seats for 60 people, who are up to 10 points more content.
- **Watchtower:** Shoots at attackers within 9 tiles as long as a healthy grown resident is within 20 tiles.
- **Wall:** Pieces of 2 by 2 tiles for 4 stone that block the way. One opening always has to remain, because every place has to stay reachable. That is why there are no siege engines: attackers take the way through the gate.
- **Storage:** Woodcutters and quarries stop at larger supplies when the town is larger.
- **Large towns are feared:** From 50 residents on, kingdoms call up more people against you, up to twice as many and at most 50.
- **Save games from 0.1 on** can still be loaded.

**Build steps**

1. Victory goals (done on 2026-12-31)
2. Large towns (done on 2026-12-31)
3. Menus, save slots and settings (done on 2026-12-31)
4. Music and sounds (done on 2026-12-31)
5. Balancing in whole games, documentation (done on 2026-12-31)

**Greatest risk:** A town that has outgrown every danger. Whole games showed exactly that, so kingdoms now raise larger armies against large towns.

**New graphics:** The six new buildings, sheep and arrows are drawn by the game.

### Version 1.1: A livelier world and a new interface

The rules stay the same, only the mountains of new worlds have another shape. Save games of all earlier versions can be loaded.

**In scope**

- Ground with soft transitions, trodden paths and moving water
- Trees, bushes, flowers and grass for every biome that sway and change with the seasons
- Mountains with peaks, crags, shadows and a snow line that moves with the seasons, gathered in long ranges and a few large massifs
- Overview of all workplaces: filled, free, with nothing to do and closed
- Buildings in several variants with shadows, smoke, lit windows, snow on the roofs and small things beside them
- Day and night, clouds, rain, petals, falling leaves and snow
- Animals that do nothing but live there, signs of work and mood above people
- Interface in wood and gold with a bar at the top, tabs at the bottom and details at the right

**Decisions**

- **Everything else new is display only.** The simulation knows nothing about it, so the same seed still gives the same game.
- **A pause stops the whole picture,** not only the rules.
- **Nights never hide anything important** and can be switched off in the settings.
- **Five tabs, one open at a time:** build, village, troops, realm, chronicle. Only what is urgent still appears by itself at the bottom right.
- **No fonts from Google.** Headings use a medieval pixel font, everything else a plain one that stays readable.
- **The chronicle is not saved.** It holds the last 60 messages since the game was started or loaded.

**Build steps**

1. Ground, paths, trees and plants (done on 2027-01-01)
2. Buildings, smoke, light, day and night (done on 2027-01-01)
3. Animals, weather and signs of life (done on 2027-01-01)
4. Theme, fonts and symbols (done on 2027-01-01)
5. Bar, tabs and all windows (done on 2027-01-01)
6. Checks and documentation (done on 2027-01-01)

## 13. Greatest risks

| Risk | Countermeasure |
|---|---|
| Scope: this is a lot for a first game | Every version is playable on its own, new ideas go on the list for later |
| Performance: 500+ residents plus a living world on a seamless map | Levels of detail, measuring early with 500 test residents, from 0.1 on |
| Anonymity: with 500 residents a single death matters less | Highlight family, companions and veterans |
| Inconsistent graphics from different sources | One main source, a fixed size of 16x16 and a shared colour palette |
| Licences of third-party assets | Rules in section 11, every third-party file is listed in [ASSETS.md](ASSETS.md) |

## 14. Open questions

- Private hobby project or a later release, for example on Steam or itch.io
- Licence of the source code
- Multiplayer as a long-term goal: if so, the technology should take it into account early
