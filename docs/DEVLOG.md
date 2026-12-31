# Crownless: Development Log

What was built in each version and what the measurements showed. Goals, rules and the roadmap are in the [design document](GAME_DESIGN.md).

All numbers are starting values. Most measurements come from a test player that plays automatically in several worlds (`tests/Simulation.Tests/Player.cs`).

## Version 0.1: Village and winter

1. Project, map and camera (done on 2026-12-30)
2. Time, seasons and saving (done on 2026-12-30)
3. Residents, needs and pathfinding (done on 2026-12-30)
4. Resources, buildings and jobs (done on 2026-12-30)
5. Leader and persuading (done on 2026-12-30)
6. Winter, defeat and fine-tuning of the values (done on 2026-12-30)

## Version 0.2: Combat and dangers

1. Stone, iron and smithy: new raw materials, quarry, mine, tools, swords and bows (done on 2026-12-30)
2. Combat rules and wild animals: attack, wounds, flight, wolves in winter, bears in the forest (done on 2026-12-30)
3. Militia and squads: alarm, selecting squads, attack, hold, retreat, morale (done on 2026-12-30)
4. Barracks and professional soldiers: training, equipping and feeding swordsmen and archers (done on 2026-12-30)
5. Bandits: camps, raids, tribute, recruiting, loot and the wish for protection (done on 2026-12-30)
6. Fine-tuning: measuring difficulty in many test worlds, checking performance with 500 residents in combat (done on 2026-12-30)

**Measured difficulty** (8 test worlds over 5 years each, shortly before the last small corrections): Villages with militia or soldiers did not perish. A large village without protection shrank to about a third. A village of four residents only survived if it paid tribute.

All images for 0.2 have been available since 2026-12-30, the selection is listed in [ASSETS.md](ASSETS.md).

## Version 0.3: Neighbours and trade

1. Large world: 512x512 tiles, four biomes, deposits per biome, overview map, keeping the display smooth (done on 2026-12-30)
2. Gold and merchants: new goods, prices, travelling merchants, trade panel, pay, tribute in gold and the wish for gold (done on 2026-12-30)
3. Neighbouring villages: location, daily calculation, growth and hunger, refugees, trade among themselves, village panel (done on 2026-12-30)
4. Trading post and caravans: choosing destination and cargo, the way there and back, relationship with every village (done on 2026-12-30)
5. Dangers on the road: bandits raid caravans and neighbours, squads as escorts (done on 2026-12-30)
6. Fine-tuning: measuring prices and the development of the neighbours in many test worlds, checking performance (done on 2026-12-30)

**Measured before the start** (one test world, still without biomes and neighbours): A map of 512x512 tiles is generated in 0.3 seconds and loaded in 0.1 seconds, the save game takes 86 KB. A long path across the map costs 22 ms on average and 47 ms at most. That is why every caravan searches its route only once.

### Step 1: Large world

**Measured** (world 42): The game is ready with a new world in 1.6 seconds. A frame takes 1.2 ms on average up close, 5.5 ms at the largest distance and never more than 11 ms. Smooth means below 16.7 ms.

### Step 2: Gold and merchants

- **Merchants:** The first one comes on the seventh day, then one every 5 to 9 days after the last one has left. They stay by the fire for two days. They always bring salt and clothing, plus 60 to 120 gold.
- **Merchant prices:** They depend on the merchant's stock. Every sale lowers the price, every purchase raises it. Buying costs 15% more than the value, selling brings 15% less.
- **Pay:** One gold per soldier every morning, can be turned off in the barracks. Paid squads have 10 more morale, because the saved food alone would not be worth the pay.
- **Salt:** One piece seasons 20 meals and raises contentment by up to 10 points.
- **Clothing:** From autumn on everyone takes one piece when eating. It lasts two winters, and people cool down only half as fast.
- **Gold ore:** A mine nearby yields 4 gold per trip. The desert is far away.
- **Bandits:** They also demand and steal gold. A new camp contains 15 gold.
- **Wish for gold:** A signing gift of 15 gold, from the second year on.

**Measured** (18 test worlds over 4 years each): The test player earns about 50 gold in the first year, 210 in the second and 360 to 430 after that. Four soldiers cost 160 per year. Villages with and without trade are of similar size after four years (26 and 28 residents, widely scattered), none perished.

### Step 3: Neighbouring villages

- **Location:** Five to seven villages, at least one per biome. The nearest is 90 to 125 tiles away, which is about two days. They keep at least 60 tiles between each other. You cannot build in a neighbouring village, and bandits do not camp right next to one.
- **Calculation:** Once a day. Meals and winter coal work as in your village. The harvest is randomly good or bad each year (50 to 130%), game feeds only a limited number of people.
- **Growth:** Only with supplies for ten days, a good mood and not in winter. The fuller a village, the slower it grows, with a limit of 60. New houses appear on the map.
- **Hunger:** After three days without enough food people leave: about a third to you, some to other villages, the rest far away. Below six residents the village is given up and remains as a ruin.
- **Refugees** come instead of ordinary strangers, not in addition. Otherwise your village grows faster than your wood and coal supplies.
- **Trade among themselves:** Every village buys food, coal and scarce goods where price and distance together are cheapest. There is no trade in winter.
- **Village panel:** Click the village or its dot on the overview map. Residents, mood and usual goods are always visible, supplies and prices only after a visit.
- **Visit:** The leader can go there in person, and since step 4 caravans also learn about supplies and prices. The leader gets something to eat there and can warm up at the fire.

**Measured**

- 12 worlds over 6 years: Farming villages grow to 40 to 60 residents. Villages in mountains, snow and desert fluctuate and see two to twelve famines per world. One of 73 villages disappeared entirely.
- 42 worlds over 4 years with the test player: 9 of the test player's villages collapsed with neighbours, 5 without. That is within the scatter. Before refugees replaced the strangers it was 13.
- The cause was the same every time: from about 30 to 50 residents on, the test player runs out of wood and coal in winter, the fire goes out and people leave. More on this in step 6.
- The daily calculation of all neighbours takes 0.03 ms.

### Step 4: Trading post and caravans

- **Trading post:** Costs 25 wood and sends out only one caravan at a time. Several caravans need several trading posts.
- **Caravan:** One to three residents, each leading a donkey with 30 goods. Leader, successor, soldiers and the wounded stay at home. Gold and provisions do not count as cargo.
- **Order:** You choose destination, carriers, goods to take along, goods to buy and gold. The last order is kept for the next journey. You can cancel while the carriers are still loading.
- **Journey:** Two to eight days in each direction, plus half a day of rest in the village. The route is searched only once, and again only if someone has built over it. Provisions come from storage, leftovers return. The carriers make their own fire on the road.
- **Winter:** No caravan sets out in winter, nor so late that it would not be back before.
- **Exchange:** Selling and buying alternate in small amounts. This way even a poor village gets goods. A village does not sell food and coal it needs itself. What cannot be sold comes back.
- **Estimate:** After the first visit the panel shows roughly what the journey will bring. The state of the last visit applies.
- **Relationship:** From 0 to 100, 50 at the start. A trade journey brings up to 6 points, a gift up to 20. Food for a starving village counts triple. The prices of a village depend half on your reputation and half on the relationship. Nothing makes it worse so far.

**Measured**

- 14 worlds over 3 years, once with and once without caravans: A journey with two carriers and simple goods brings 31 gold on average. Together with the merchants this makes 398 instead of 341 gold after three years. The villages become equally large, one collapsed in each case.
- 30 swords, pieces of clothing or tools bring 110 to 160 gold in the best village, 30 wood or coal only 20 to 25. Buying cheaply and selling elsewhere at a profit barely works in this amount on average, there is no endless source of gold.
- The straight line underestimated journeys by up to 55%. The game therefore now measures the real route.

### Step 5: Dangers on the road

- **Ambushes on caravans:** From the second year on. Every leg has an 8% risk of an ambush, plus up to 15% for valuable cargo and 8% for a bandit camp in the area. In the second year there are two robbers, one more every year and for every 80 gold of cargo value, eight at most.
- **Without protection:** The carriers do not resist and are never hurt. Every robber takes what they can carry. If nothing is left, the caravan turns back. If there is a camp, the loot ends up there and you can recover it.
- **Escort:** A squad of soldiers or militia comes along, halves the danger and fights. It needs provisions, is missing in the village and takes no orders until it returns. If a thief dies or flees while the escorts can still reach them, their loot comes back.
- **Display:** The caravan panel shows the danger for both ways and the number of robbers beforehand.
- **Raids on neighbours:** From the second year on, never in winter, with a chance of 3% per day for one of the villages, 5% with a camp. Full and rich villages are hit more often. Swords and bows in storage help them defend themselves, so you can protect them with weapons. A plundered village loses people, 40% of its gold, 25% of its food and 20% of its other goods.
- **Still harmless:** Wolves, bears and the guards in the bandit camp leave travelling caravans alone.
- **Not possible yet:** Your squads cannot defend a neighbouring village during a raid. (Possible since step 4 of version 0.4.)

**Measured**

- 14 worlds over 3 years, once with and once without escorts: Without protection there were 2.1 ambushes on 5.1 trade journeys, costing 26 gold and 48 goods. With protection there were 1.1 ambushes, 11 gold and 23 goods, although the test player gets soldiers only late. The villages become equally large (42 and 44 residents).
- Four soldiers almost always repel two to three robbers, one or two are not enough. This is based on about a dozen fights.
- Before, the danger was half as high again. Without protection there were 2.5 ambushes on 4.6 trade journeys, which was too much.
- Neighbours in 14 worlds over 6 years: 107 raids, 68 of them repelled, 121 dead. The villages still grew from 1666 to 2768 residents in total, 3 of 85 were abandoned.

### Step 6: Fine-tuning

- **Forest:** Felled trees grow back two and a half times as fast, but never denser than a natural forest. A woodcutter shows how many trees are left nearby and recommends a new location below 60.
- **Winter warning:** If there is not enough coal, the game says so on the first day of autumn and names the number of days. Three days before winter the message always comes, as before.
- **Rich neighbours:** From 5 gold per resident on, a village buys and consumes three times as much salt, tools and clothing. This brings the gold from the desert back into circulation.
- **Small neighbours:** Hunting now feeds about nine people in mountains and desert, six in winter. If fewer than six are left after a raid, they give up the village.

**Measured**

- **Why large villages collapsed in winter:** It was mostly the test player's fault. It never built more than two woodcutters but almost 50 hunter's lodges. From 30 residents on there was not enough wood, therefore no coal, and the fire went out.
- **Villages of the test player, 21 worlds over 4 years:** Before, the fire went out temporarily in 10 worlds in winter and 4 villages collapsed. Now it goes out in only one, no village collapses, and after four years 42 to 64 people live there. With enough woodcutters but without the other changes there were still 8 worlds without fire and 3 destroyed villages.
- **Limit:** World 20 has very little forest at the start. In a longer run the village there collapsed in the sixth winter with 64 residents. Growing large in such an area requires buying wood or coal.
- **Neighbours, 28 worlds over 10 years:** Farming villages grow from 29 to 57 residents on average, snow villages from 21 to 39. Mountains and desert hover around 20. 2 of 170 villages were abandoned, there were 244 famines.
- **Prices:** Stable over ten years. 60 items bring in the best village: wood and coal around 40 gold, food 60 to 75, bows 180, tools 200, clothing 225, swords 270.
- **Reselling:** The best round trip brings 10 to 15 gold on average and about 50 at most in two weeks. There is no endless source of gold.
- **Performance:** A village of 200 people and eight caravans at once needs 0.2 ms per tick, the slowest tick 16 ms. 500 residents need 0.4 ms, 500 fighters on the march 5.5 ms.
- **Goal of 0.3:** In four test worlds the test player earns gold with its own goods and uses it to buy salt or clothing from neighbours. The neighbours change over five years without it. Both are now checked by a rule test.
- **Left open:** Hunting fed villages of any size, so farms were hardly needed. This has been fixed since step 1 of 0.4.

All seven images for 0.3 have been available since 2026-12-30, the selection is listed in [ASSETS.md](ASSETS.md). Ground, trees and cacti are drawn by the game itself for now.

## Version 0.4: Lords and vassals

1. Game and campaigns: limiting hunting and measuring villages again, sending squads to foreign villages with provisions and a shared route (done on 2026-12-30)
2. Battles for villages: visible defenders, victory and defeat, plundering, consequences for reputation and relationship, captives (done on 2026-12-30)
3. Submission and tribute: by victory or consent, setting tribute, realm panel, colours on the map (done on 2026-12-30)
4. Loyalty: refused tribute, revolts, stationing troops, troops as tribute (done on 2026-12-30)
5. AI kingdoms: emergence from the third year on, envoys with demands, visible armies against your village (done on 2026-12-31)
6. Your village as a vassal: paying tribute, receiving protection, ransom and revolt (done on 2026-12-31)
7. Fine-tuning: measuring difficulty and the development of the kingdoms in many test worlds, checking performance with large battles (done on 2026-12-31)

**Measured before the start**

- **Squads did not get far enough.** 39 people in five squads turned back hungry shortly before their goal on the way to the nearest village in two of three worlds and then ran back and forth. Nobody reached a village six days away within six days, although the squads there were already hungry from the first march when they started. That is why campaigns came first.
- **Orders over long distances stuttered.** Everyone searched their own path, an order to five squads took up to 166 ms. A campaign therefore searches its route only once, like a caravan.
- **Starting position in 12 worlds:** Five to seven villages with 10 to 34 residents and 2 to 8 weapons, two to eight days away. Small squads are therefore enough at the start. Farming villages grow to around 57 residents in ten years and thus become the strongest villages on their own.

### Step 1: Game and campaigns

- **Game:** The map is divided into areas of 32 by 32 tiles. There is a lot of game in the forest and little on open land. Every hunt takes one animal, an area hunted empty recovers in 20 days. The hunter's lodge shows the population and how many people the area feeds in the long run. If no game is left, other buildings get the workers.
- **Farms are worthwhile:** A field yields 10 instead of 5 grain, and one batch turns 4 grain into 8 bread instead of 2 into only 4. Before, the grain was left lying because the bakers could not keep up.
- **Planning a campaign:** The village panel has a "Campaign" button. There you choose the squads and see distance, provisions and what is missing. Several campaigns at once are possible.
- **Provisions:** They last for the way there and back and three days on site. The rest returns to storage.
- **March:** Everyone gathers at the storage and sets out on a shared route. On the road they take no orders and are not ambushed. You can call them home at any time.
- **Field camp:** A fire of its own burns just outside the village. The squads listen again here but go no further than 45 tiles. A retreat leads to the field camp. The wounded stay there and come home with the others at the end.
- **Returning on their own:** They turn back when the provisions only last for the way home, winter approaches or nobody can fight any more.
- **Alarm:** "Alarm" and "All-clear" leave squads on a campaign alone.
- **The village did not react yet.** Defenders and battles came with step 2.

**Measured**

- **Villages with limited game:** In 21 worlds over four years no village died out. In the end 19 to 60 people lived there, 45 in the middle. With the old values and the old test player eight of twelve villages died out with limited game.
- **The test player had to learn too:** It now builds farms earlier, hunts only where game is left, keeps more food for itself and no longer starts dozens of construction sites at once. Individual people still starve in some worlds.
- **Campaigns:** In three worlds all squads reached their villages, turned back in time and returned complete.
- **Performance:** A campaign of almost a hundred people needs about 12 to 27 ms at departure, then 0.1 to 0.2 ms per tick.

### Step 2: Battles for villages

- **Attack:** Outside the village the squad panel has an "Attack village" button. It asks for confirmation and names the number of defenders beforehand. Then all squads of the campaign attack.
- **Defenders:** One in four residents fights, with swords and bows from the village's storage, otherwise with bare hands. They are tinted slightly red. Everyone else hides in the houses.
- **Victory:** The village surrenders when at most two in five defenders are still standing. The game then stops, and you decide: plunder or spare, with or without captives. Since step 3 you can also subjugate the village.
- **Loot:** At most half of every stock and only what your healthy people can carry. It comes home with the campaign.
- **Consequences:** An attack costs 6 reputation, plundering another 10. The relationship with all other villages drops too. Those who consider you hostile (relationship below 15) only accept gifts. This fades slowly.
- **Defeat:** The attack fails when nobody fights any more or you withdraw. Anyone lying wounded in the village is then captured.
- **Captives held by you:** They eat with you and go home after ten days. Until then you can release them, return them for ransom or persuade them. Without food they run away.
- **Your people in captivity:** The ransom is 20 gold per person. A victory over the village frees them too. Anyone not free after ten days stays there forever.

**Measured**

| Village | Not enough | Close | Safe victory |
|---|---|---|---|
| 15 residents, 2 weapons | | | 8 militia or 4 soldiers |
| 30 residents, 5 weapons | 8 militia or 4 soldiers | 12 militia | 16 militia or 8 soldiers |
| 50 residents, 10 weapons | 16 militia or 8 soldiers | 12 soldiers | 24 militia |

- **Scope of the measurement:** Two worlds with a total of 12 battles per case. A battle lasts 65 to 273 ticks, so up to almost a day.
- **Losses:** A safe victory over the medium village costs less than one death on average. A defeat costs about one to three dead and two to eight captives.
- **Performance:** A battle with almost a hundred attackers needs 1 ms per tick, the slowest 8 ms.

### Step 3: Submission and tribute

- **Subjugating after a victory:** Costs 4 reputation and 5 relationship with all other villages. Nobody is abducted or plundered, and captives on both sides are freed. Loyalty starts at 30.
- **Consent:** When your leader stands by the village fire, they can negotiate. Relationship, reputation, charisma, relative strength, hunger and a raid within the last 20 days make up the chance, 90% at most. The village panel shows it beforehand. After refusing, the village does not talk about it for 20 days. Loyalty starts at 60.
- **Tribute:** You set gold and goods separately for each vassal. There are four levels: none, low, medium and high. These are 0, 10, 20 or 40% of its gold and 0, 8, 16 or 30% of the goods it sells. The tribute arrives in storage directly without a caravan.
- **Loyalty:** Without tribute it rises by 10 per year. Every type of tribute costs 4, 9 or 15 per year depending on the level (since step 4, before 4, 10 and 20), famine another 20. A raid nobody repels costs 5. Gifts raise it.
- **Without consequences at this point:** Even with loyalty 0 a vassal kept paying. Refusal and revolt came with step 4.
- **Your realm:** With the first vassal your village becomes the capital. You choose a name and one of six colours in the realm panel. Banners in your colour fly in the capital and at the vassals, and the overview map connects them with lines.
- **Vassals in everyday life:** You know their supplies every day, cannot attack them and can release them into freedom at any time.

**Measured** (8 worlds with 50 villages over four years, all as vassals with the same level, still without refusal and revolts)

| Tribute | Residents grassland (start 28) | Mountains (16) | Snow (20) | Desert (13) | Gold in year 1 and 4 per village | Loyalty at the end (start 30) |
|---|---|---|---|---|---|---|
| None | 47 | 21 | 40 | 23 | 0 and 0 | 62 to 70 |
| Low | 45 | 18 | 37 | 18 | 15 to 37 and 7 to 26 | 28 to 38 |
| Medium | 46 | 14 | 33 | 14 | 29 to 59 and 6 to 27 | 0 |
| High | 46 | 8 | 31 | 10 | 52 to 99 and 0 to 22 | 0 |

- **High tribute only pays off briefly:** Mountain and desert villages shrink under it, and their gold runs dry. Farming villages can bear it, only loyalty is a brake there.
- **Gold shares lowered:** At first they were 15, 30 and 50%. That made mountain villages shrink even with low tribute.
- **Not measured:** how quickly the test player gets vassals on its own. It does not lead campaigns yet.

### Step 4: Loyalty

- **Refusal:** Below 25 loyalty a vassal pays nothing and sends nobody. The demanded tribute still keeps lowering loyalty until you reduce it.
- **Revolt:** Below 10 loyalty the village rises up with a 10% risk per day, never in winter. Without squads on site it is free immediately. Its relationship with you drops by 20, and the other vassals lose 5 loyalty.
- **Fighting a revolt:** If squads are in the village, the game stops and the battle takes place on the map. If you win, the village stays a vassal with 30 loyalty. If you lose or withdraw, it is free. Reputation does not suffer.
- **Stationing:** Squads march there as on a campaign and stay even in winter until you call them home. The village feeds them. They lower the risk of a revolt, but never below 2% per day.
- **Protection:** Stationed squads count in raids, but the battle is only calculated. A raid repelled together brings 5 loyalty. Your people can be wounded.
- **Troops as tribute:** A vassal sends about 5, 10 or 15% of its people depending on the level, eight at most, with weapons from its storage. They arrive on a payment day, eat with you, follow your orders and go home at the start of winter. They do not work and do not count as residents. Every loss costs 4 loyalty.

**Measured** (8 worlds with 50 villages over four years, all vassals without stationed squads)

| Tribute (gold/goods/troops) | Loyalty at the start | Freed villages | Revolt on average after | Payments per village | Gold and goods value per village |
|---|---|---|---|---|---|
| Low/low/none | 30 | 0 of 50 | never | 11.6 | 367 |
| Low/low/low | 30 | 8 of 50 | 3.3 years | 7.6 | 219 |
| Medium/medium/none | 30 | 50 of 50 | 2.6 years | 2.0 | 122 |
| High/high/none | 30 | 50 of 50 | 1.2 years | 1.0 | 124 |
| Medium/medium/medium | 60 | 50 of 50 | 3.0 years | 5.8 | 343 |
| High/high/high | 60 | 50 of 50 | 1.6 years | 3.0 | 335 |

- **Leniency pays off in the long run:** Low tribute brings the most in four years, and no village rises up. High tribute brings only a few payments.
- **Burden lowered:** With the old values, villages rose up after a victory with high tribute before they had paid even once.
- **Not measured:** how much stationed squads reduce revolts over the years. The rules for this are only tested individually.

### Step 5: AI kingdoms

- **Grace period:** In the first two years no village attacks another one. Older save games get at least one year after loading.
- **Emergence:** From the third year on the strongest free village tries to subjugate a weaker one nearby, with a chance of 5% per day. While there is no kingdom, the chance slowly rises. There are at most two kingdoms with three vassals each, and one village stays free. Everything rests in winter.
- **Same rules:** Vassals of foreign kingdoms pay tribute, lose loyalty and rise up. If a kingdom loses all vassals or its capital, it falls apart. Their battles are only calculated.
- **Envoy:** The envoy comes to the fire, the game stops, and they wait for two days. They demand a quarter of bread, meat, wood and gold, more after every payment. Paying brings a year of peace and costs 3 reputation. A small gift brings 12 days. Refusing or staying silent brings an army.
- **When nobody comes:** Not to villages with fewer than 10 residents, with food for fewer than five days or with considerably more fighting strength than the army, and not shortly before winter. If you have attacked a village of the kingdom, only winter still counts.
- **Army:** 4 to 28 fighters (20 at most before step 7), at most half as many as your residents. The envoy names the strength. It gathers for three days, marches visibly across the map and is missing in its villages for that long. The attack stops the game.
- **Outcome:** When only 40% are left standing, the army flees. This brings you 8 reputation and captives, and its vassals lose 15 loyalty. If it holds your storage without resistance, it takes at most a third of the supplies. In both cases there is a long peace afterwards. Since step 6 you also become a vassal after a defeat.
- **Your vassals:** Kingdoms march against them too. You are warned a few days ahead, stationed squads join the fight. This battle is only calculated.
- **What you see:** Orange and light grey banners, lines and a legend on the overview map, your opponent as a red dot. The envoy carries a scroll above their head until there are dedicated images.

**Measured** (10 worlds, five or six years, the test player always refuses, calls the militia and has no professional soldiers)

| What | Result |
|---|---|
| First kingdom | in all 10 worlds in the third year |
| First envoy | once in the third, five times in the fourth, twice in the fifth and twice in the sixth year |
| Envoys | 13, one or two per world |
| Attacks | 13, of which 12 repelled and one ended in plundering |
| Fallen | 0 to 4 per world |
| Lost villages | none |

- **Hunger as an exception:** Before, a kingdom pressed a village that was already starving, and the game was lost. Since then they leave starving villages alone.
- **Founding ensured:** In one world no kingdom emerged for six years at first. That is why the chance now rises.
- **Not measured:** attacks on your vassals over the years, because the test player has none, and villages with many professional soldiers. Both are only tested individually.

### Step 6: Your village as a vassal

- **Becoming a vassal:** After a defeat with medium tribute, or voluntarily with the envoy with low tribute. Voluntarily costs 3 reputation. In both cases your own vassals lose 10 loyalty but stay with you.
- **Tribute:** At the start of spring, summer and autumn the lord takes bread, meat, wood and gold. The same shares apply as for your vassals: 8, 16 or 30% of the goods and 10, 20 or 40% of the gold. The lord always leaves you food for five days. After every quiet year they demand one level less, down to low tribute.
- **Protection:** 40% fewer bandits come. Before a raid the lord sends 2 to 8 helpers who follow your orders and go home afterwards. They do not join campaigns or caravans. No kingdom threatens you while you are a vassal.
- **Ransom:** 40 gold plus 3 per resident (before step 7: 60 and 5). The lord then keeps the peace for a year.
- **Revolt:** The lord sends an army. If you repel it, you are free. If you lose, it plunders, and the tribute is high afterwards. An attack on one of the lord's villages also counts as a revolt. If there is not enough time before winter, the army comes in spring.
- **Free without doing anything:** When the lord cannot raise an army any more on a payment day or their kingdom falls apart.
- **What you see:** a panel for the lord, their banner above your village and the line to them on the map. Submission, ransom and revolt ask for confirmation.
- **Fixed along the way:** The alarm button sent a levy home instead of calling the militia.

**Measured**

| The same raid, militia called | Free village (13 worlds) | Vassal (14 worlds) |
|---|---|---|
| Bandits | 14 to 25 | 6 to 15 |
| Robbed | in 10 worlds, 100 to 280 goods | never |
| Dead | 0 to 6 | 0 or 1 |

- **Helpers alone were not enough:** Even nine helpers changed almost nothing against 20 bandits, because most have no weapons. That is why the lord now also guards the roads.
- **Revolts:** In 10 worlds over seven years the test player submitted and rose up in spring after at least 30 days. 11 of 13 revolts succeeded, mostly with 30 to 60 residents. Both failed ones were in world 42 with 24 and 17 residents. No village perished.
- **For step 7:** Armies rarely win against called militia, so revolts are rather easy. A village that never defends itself against bandits lost almost all residents after many deaths at once (47 down to 7 in ten days).
- **Not measured:** how long it really takes to save up for the ransom, because the test player spends its gold right away, and how your own vassals behave while you serve a lord yourself.

### Step 7: Fine-tuning

- **Stronger armies:** Against you kingdoms call more people to arms, at most half as many as your residents and 28 at most. After a revolt it is up to 60% of your residents. With the gold of its vassals the capital buys swords until seven in ten fighters have a weapon.
- **Slower kingdoms:** 25 instead of 15 days pass between two conquests, and after a founding it takes at least 30 days until the next kingdom.
- **Revolts against foreign lords:** They succeed more often because the lord leaves a larger part of their people at home.
- **Ransom:** 40 gold plus 3 per resident instead of 60 and 5.
- **Mourning:** A death lowers everyone's contentment by 20. From ten residents on it becomes less, at 40 it is only 5.
- **Fixed along the way:** With many squads the list on the right stuck out of the screen, and the first squads could not be clicked. It can now be scrolled with the mouse wheel.

**Measured** (seven years each, the test player always calls the militia when an army comes)

| Way of playing | Worlds | Result |
|---|---|---|
| Refuses, militia only | 9 | 18 of 22 attacks repelled, before 21 of 22 |
| Refuses, four professional soldiers | 8 | all 19 attacks repelled, one village later perished through hunger and people leaving |
| Submits, revolt in spring | 8 | 8 of 14 revolts succeeded, one village perished |
| Submits, saves for the ransom | 8 | free in every world, 12 ransoms for 109 to 250 gold after 17 to 51 days |
| Two vassals of its own, low tribute | 6 | all 8 attacks repelled, one vassal lost to a kingdom |
| Never defends itself against bandits | 6 | 13 to 32 dead, but at most 7 people leave, before 19 to 55 |

- **A revolt needs a large village:** Five of the six failed revolts started with at most 33 residents, the sixth with 37. From 41 residents on all succeeded.
- **Development without you** (6 worlds, up to twelve years): The first kingdom emerges in the third or fourth year, the second one to three years later or not at all. About one in four to five revolts against a foreign lord succeeds (2 of 9), before almost none.
- **Open for 0.5:** After about six years the world is divided up and hardly changes any more. Wars between the kingdoms, collapse and new villages are meant to solve this.
- **Performance in the simulation:** The largest army (28) against 200 called residents needs 7 ms per tick, the slowest tick 38 ms. A raid of 30 bandits on the same village needs 3 ms, the slowest tick 14 ms. At 5x there are 20 ms available per tick.
- **Performance in the game:** The same battle at 5x shows 95% of the frames in less than 8 ms. At normal speed there was a single frame of 32 ms.

### Graphics

Until all images are there the game draws placeholders. Squads and armies use the existing swordsmen and archers, recoloured by kingdom. The leader's house becomes a royal hall while you have vassals.

| Image | Purpose | From step |
|---|---|---|
| Banner in neutral white, coloured by the game (done on 2026-12-31) | Which realm villages and armies belong to | 3 |
| Royal hall (done on 2026-12-31) | Capital of a realm | 3 |
| Envoy (missing) | Demands and negotiations | 5 |
| King and queen (missing) | Rulers of a realm | 5 |

### Clean-up for the first upload

All code, tests and documents are now in English. The game speaks English and German and can be switched at any time, the German texts are in `locale/de.po`.
