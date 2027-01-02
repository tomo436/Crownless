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
- **What you see:** Orange and light grey banners, lines and a legend on the overview map, your opponent as a red dot. The envoy carried a scroll above their head until there were dedicated images (2027-01-02).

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

All images have been available since 2027-01-02. Squads and armies use the existing swordsmen and archers, recoloured by kingdom. The leader's house becomes a royal hall while you have vassals.

| Image | Purpose | From step |
|---|---|---|
| Banner in neutral white, coloured by the game (done on 2026-12-31) | Which realm villages and armies belong to | 3 |
| Royal hall (done on 2026-12-31) | Capital of a realm | 3 |
| Envoy (done on 2027-01-02) | Demands and negotiations | 5 |
| King and queen (done on 2027-01-02) | Rulers of a realm | 5 |

### Clean-up for the first upload

All code, tests and documents are now in English. The game speaks English and German and can be switched at any time, the German texts are in `locale/de.po`.

## Version 0.5: Wars and alliances

### Step 1: Wars between AI kingdoms

- **Declaration:** Outside winter a kingdom starts a war with a chance of 4% per day, if it has at least 80% of the strength of its opponent and is not starving. A new kingdom stays quiet for 20 days, and after a peace both sides rest for a year. Anyone who is currently dealing with you starts no war.
- **Armies:** They gather in the capital for two days, then walk along a real route. The capital sends 80% of its fighters, loyal vassals half of theirs. Until they return these people are missing at home. An army only sets out if it arrives before winter. If someone builds on its route it looks for a new one.
- **Target:** The nearest enemy vassal the army is at least as strong as. The capital is only attacked with one and a half times the strength, or when no vassals are left.
- **Defence:** The strength of the village plus 10%, plus 40% of the strength of its lord. A capital gets the same help from its vassals.
- **Victory:** The village changes its lord and pays 20% of its gold. If the victor already has three vassals the village is free. If the capital falls the kingdom is over.
- **Weariness:** 1 per day, 25 for a defeat, 5 less for a victory. A lost battle costs the losing kingdom 8 loyalty with each of its vassals. At 100 there is peace, and whoever is at least 20 more weary pays 30% of its gold.
- **You and the war:** A kingdom at war sends you neither envoys nor armies, unless you have provoked it. If you revolt it calls its army back at once. Armies against your vassals now march visibly as well, with only the people who are really on the road.
- **In the game:** Armies walk as a column with a banner in the colour of their kingdom. A click shows origin, size, destination and arrival. The list at the bottom right names the war and jumps to the armies, the overview map shows armies and a red line between the opponents.
- **Save game:** Version 23. Armies from older save games go home.

**Measured** (40 worlds over twelve years, without you)

| | With wars | Without wars |
|---|---|---|
| Wars | 61, none in 8 worlds | 0 |
| Villages that changed their lord in a war | 106, another 11 became free | 0 |
| Conquered capitals | 28 | 0 |
| Kingdoms founded / fallen | 108 / 49 | 75 / 5 |
| Last change of rule, on average | year 9.2 | year 6.7 |
| Residents of all neighbours, on average (fewest) | 232 (167) | 231 (167) |
| Abandoned villages | 2 | 2 |

- **Wars do not bleed the world dry:** The number of residents is the same with and without wars.
- **Length:** 39 days on average, 100 at most. 33 of 178 attacks were repelled.
- **First attempt:** Kingdoms fell apart as soon as they lost their last vassal, so most wars were over after one battle. Now they fight on until peace, and lords help their vassals more.
- **Open for step 2:** In 8 of 40 worlds there is no war within twelve years, for example because a second kingdom never emerges.
- **Performance:** Planning a march takes 7 ms on average and 18 ms at most, once per march. On the road an army costs almost nothing.

### Step 2: Rulers and collapse

- **Rulers:** Every foreign kingdom has a king or queen with a name and an age. Founders are 45 to 70 years old, heirs 25 to 50. They age one year per year of the game.
- **Death:** The chance per year is the age minus 45 in percent, but at least 1%. At 60 that is 15%, at 70 it is 25%.
- **Vassals:** After a death each vassal loses 15 loyalty, 25 if the ruler was greedy. Whoever was already refusing tribute leaves at once, and so does a village that is now wavering and at least as strong as the capital. If no vassals are left the kingdom falls apart, during a war only after peace.
- **The heir:** Decides anew how much tribute is demanded, 4 of 10 are greedy. Heirs do not inherit the grudge against you or the rising demands. In a war the death adds 15 weariness.
- **If you are a vassal:** Your oath and your tribute stay the same. But wavering vassals send no troops, so a revolt is easier after a death.
- **In the game:** The panel of a capital and the panel of your lord name the ruler, age and greed. Envoys speak in the name of their ruler. Messages announce a death, the heir and the villages that leave.
- **Save game:** Version 24. Kingdoms from older save games crown a ruler when loaded.

**Measured** (60 worlds over twelve years, without you)

| | With deaths | Almost without deaths |
|---|---|---|
| Rulers who died | 64, none in 15 worlds | 4 |
| Villages that left after a death | 33 | 3 |
| Kingdoms founded / fallen | 152 / 83 | 146 / 73 |
| Kingdoms that fell within 20 days of a death | 20 | 1 |
| Residents of all neighbours, on average | 226 | 229 |

- **About one death in three ends a kingdom.** The others survive it, but weakened.
- **First attempt:** With founders from 40 to 65 no ruler died in 24 of 60 worlds, so founders are now a little older.
- **Open for step 3:** Villages that die out stay empty, 9 in 60 worlds after twelve years.

### Step 3: New villages

- **Emigrants:** From the second year on, a village with at least 70% of its possible residents, a good mood and food for 12 days can send out ten people in spring or summer. They take their share of the supplies. They prefer an abandoned village nearby, otherwise they found a new one. Only one such group is on the road at a time.
- **Number of villages:** At most ten, including the abandoned ones. Emigrants stop at eight, so there is room for your own.
- **Lord:** The new village belongs to the realm of the village it comes from, if that realm can still take a vassal. Villages founded by your vassals are yours.
- **Your daughter village:** "Found a village" on the overview map lets you choose a place, at least 50 tiles from you and 60 from other villages. An abandoned village has a "Resettle" button. You send 8 to 15 people with wood, coal, gold and food for the journey and 20 days. At least five people stay with you, and so do leader, successor and soldiers. The group must arrive five days before winter.
- **As a vassal:** It starts with 80 loyalty and pays nothing until you decide otherwise. If you had no realm yet, you have one now.
- **In the game:** Settlers walk visibly across the map like an army. A click shows origin, size, destination and arrival, and the list at the bottom right jumps to yours.
- **Save game:** Version 25. Older save games have no settlers on the road.

**Measured** (60 worlds over twelve years, without you)

| | With new villages | Before (step 2) |
|---|---|---|
| New villages founded / ruins resettled | 104 / 4, none in 3 worlds | 0 |
| Inhabited villages per world, on average | 7.7 | not measured, 5 to 7 at the start |
| Villages that stand empty at the end | 4 | 9 |
| Residents of all neighbours, on average (fewest) | 257 (162) | 226 (156) |
| Kingdoms founded / fallen | 213 / 119 | 152 / 83 |

- **New villages survive:** 106 of 108 were still inhabited after twelve years.
- **Daughter villages** (40 worlds, 8 and 15 settlers, five years, no protection at all): 79 of 80 were still inhabited, but only 27 were still yours. The others were taken by a kingdom or fell away. Protection is worth it.
- **First attempt:** With twice the chance and no limit for emigrants there were 9.6 villages per world after twelve years, and no room for your own.
- **Performance:** Setting out takes 4 ms on average and 24 ms at most, once per group.

### Step 4: Alliances

- **Negotiating:** The leader offers an alliance at the village fire. Relationship, reputation and charisma count, plus 15 points for a foreign kingdom that threatens you both, 30 if the village is a capital at war, and 10 if one of you was there within a year. At most three alliances, only one of them with a kingdom. Vassals cannot form alliances, and neither can you while you have a lord.
- **Offers:** Good friends offer an alliance on their own, and so does the weaker kingdom when the other one is 1.3 times as strong. A messenger comes to your fire and waits two days.
- **Trust:** Starts at 50, grows by 10 a year and drops by 8 each time an ally sends you fighters. Below 25 nobody comes any more, below 10 the ally ends the alliance, and also if the relationship falls below 30.
- **Help for you:** When bandits make demands or an army sets out, every ally sends one person per three enemies, 2 to 6, but at most 40% of its fighters. They form their own squad, follow your orders and go home when the danger is over. They do not go on campaigns.
- **Help for allies:** A raid on an ally is announced at least four days plus the travel time ahead. A kingdom that wants to subjugate an ally, or attacks an allied capital in a war, has to send a visible army and gathers for four days instead of two. A messenger asks for help. Your squads join the defence, are fed there and come home on their own.
- **What your word is worth:** Whoever comes gains 25 trust, 8 relationship and 3 reputation. Refusing costs 25 trust and 2 reputation, a broken promise 45 trust and 6 reputation. Squads that arrive too late cost only 10 trust.
- **Breaking:** Possible at any time after a second click. It costs 6 reputation and 25 relationship, and the other allies lose 10 trust. You cannot attack an ally directly, but an attack on a vassal of an allied kingdom breaks the alliance.
- **Pact of the kingdoms:** If you have vassals and your realm is 1.3 times as strong as each of the two kingdoms, they can join forces. They then no longer wage war on each other, the partner adds fighters to every army against you, and an attack on one angers both. The pact ends when you are weaker than one of them or ally with one yourself.
- **In the game:** An "Alliance" button next to "Negotiate", a panel for the messenger, entries in the list at the bottom right and a green frame for allies on the overview map.
- **Save game:** Version 26. Older save games have no alliances.

**Measured** (40 worlds per row over twelve years, two allies near you from the second year on, 80 villages in total)

| When an ally asks for help | Still allied at the end | Not under a foreign lord | Alliance ended: distrust / conquered |
|---|---|---|---|
| Eight militia fighters always go | 71 | 76 | 0 / 9 |
| Always refused | 35 | 68 | 35 / 10 |
| Always promised, nobody goes | 27 | 67 | 42 / 11 |
| No alliances at all | - | 52 | - |

- **How often:** With two allies one asks for help about every two years, 167 times because of bandits and 20 times because of an army.
- **Help works:** With eight militia fighters on site 140 of 145 raids were repelled.
- **An alliance protects even without your squads,** because a kingdom has to send a real army and cannot use all its fighters.
- **First attempt:** Allies were raided no more often than others and asked for help only every four years. Bandits now prefer them.
- **Pact:** Rare. With two vassals and 40 residents it came about 6 times in 40 worlds.
- **Not measured:** how much helpers change battles in your own village. That belongs to the fine-tuning.

### Step 5: Fine-tuning

- **Stronger armies against you:** At most 55% of your residents instead of half, after a revolt 65% instead of 60%. Capital and vassals call up slightly more people as well. The upper limit of 28 stays.
- **Allies tire less quickly:** Sending you fighters costs 4 trust instead of 8. Bandits make demands about three times a year, and that used up more trust than even a faithful ally could win back.
- **Marches:** During a war only one kingdom plans its march per day, because the search for a long route is expensive.
- **Faster debug build:** The simulation is now always compiled with optimization. The editor runs the debug build, and there long routes took about four times as long. All rule tests now finish in 20 seconds instead of 95.

**Measured: the world without you** (60 worlds over twelve years)

| | Year 3 | Year 6 | Year 12 |
|---|---|---|---|
| Residents of all neighbours, on average | 189 | 211 | 263 |
| Inhabited villages per world | 6.1 | 6.8 | 7.7 |
| Kingdoms per world | 1.0 | 1.5 | 1.7 |
| Independent villages per world | 4.1 | 2.4 | 2.6 |
| Changes of rule in this year, per world | 1.8 | 1.9 | 1.8 |

- **The world no longer freezes:** The last change of rule comes in the last year on average. In 0.4 the world was divided up after about six years. The values of year 3 are from the run just before the change to the marches.
- **Kingdoms:** 208 founded and 108 fallen, 136 wars, none in 3 worlds. At the end there are 6 ruins in all 60 worlds together.

**Measured: whole games** (16 worlds over eight years each, the test player calls the militia and waits in the village)

| Way of playing | Before | Now |
|---|---|---|
| Refuses, militia only: armies repelled | 31 of 32 | 33 of 36 |
| Submits, revolt in spring: revolts won | 17 of 20 (10 worlds) | 22 of 31 |
| Two allies, always helps them: armies repelled | not measured | 18 of 19 |
| Days on which an ally trusts you too little to help | 33% (12 worlds) | 1% |

- **Correction for 0.4:** The 18 of 22 repelled armies measured there came from too small a sample. The same 16 worlds with version 0.4 give 46 of 49.
- **Fewer armies than in 0.4:** 36 instead of 46 envoys in the same worlds, because the kingdoms are busy with each other.
- **Your vassals need protection:** With two vassals and no squads stationed there, all 6 attacks on them succeeded in 16 worlds.
- **Too much:** With armies of up to 60% of your residents only 29 of 47 were repelled, revolts included, and 2 of 16 villages perished.

**Measured: helpers in your own village** (33 villages from real games with 41 residents on average, the same attack each time)

| Allies | Army of 20 repelled | Dead | Raid of 21 without losses | Goods stolen |
|---|---|---|---|---|
| None | 23 | 6.2 | 23 | 76 |
| One | 30 | 3.2 | 27 | 42 |
| Two | 32 | 2.2 | 30 | 12 |
| Three | 33 | 1.8 | 33 | 0 |

- **Helpers do not replace your militia:** Without it even three allies stop only 15 of 33 armies and 2 of 33 raids.
- **Waiting pays off:** Militia that runs towards the army one squad at a time repelled only 3 of 33. In the village it was 23.

**Performance** (ten villages, two kingdoms at war, four caravans, 200 residents)

- **Simulation:** 0.1 ms per tick on average, 28 ms in the slowest one. Before the changes it was up to 84 ms. A new performance test keeps an eye on it.
- **In the game at 5x:** 95% of the frames in less than 9 ms, even at the largest distance and with the overview map open. The slowest single frame took 23 ms.
- **Not measured:** how your own daughter villages fare in whole games over many years, because the test player founds none.

## Version 0.6: Families and disasters

1. Families: weddings, births, growing up, old age, ruling family, administration, heirs of foreign rulers (done on 2026-12-31)
2. Disasters: epidemics, healer, fires, wells, droughts, snowstorms (done on 2026-12-31)
3. Homelands: starting in snow or desert, choice before a new world (done on 2026-12-31)
4. Fine-tuning in whole games (done on 2026-12-31)

- **Own random numbers:** Families and disasters draw from a separate stream. The world, neighbours and enemies of a seed stay as they were.
- **Save games** have version 27. Older ones get a founding family and disasters switched on.
- **First values were far too harsh:** 5 of 14 villages perished, without disasters none of 12. Epidemics and fires are rarer since then.
- **Droughts were the real killer:** With half the harvest lost, 9 of 14 villages perished, almost all in the first autumn after a dry summer. A drought now takes 30%, and a well costs only wood instead of stone.
- **Poor soil needs planning:** A test player who builds as few fields in snow and desert as in grassland starves there. Since then it plans by the yield of the soil.

**Measured: homelands** (test player over eight years, disasters on, militia only)

| Homeland | Worlds | Perished | Residents at the end, average of all worlds | Children among them |
|---|---|---|---|---|
| Grassland | 8 | 1 | 66 | 24 |
| Snow | 8 | 3 | 41 | 18 |
| Desert | 16 | 5 | 61 | 22 |

- **A healer pays off:** In 8 worlds each nobody died of an illness with a healer, without one 17 people did.
- **Small samples:** The numbers show the order of difficulty, not exact shares. Whether a village perishes often depends on a single bad autumn.

## Version 1.0: The whole game

1. Victory goals (done on 2026-12-31)
2. Large towns: townhouse, pasture, weaver, chapel, watchtower, wall (done on 2026-12-31)
3. Main menu, save slots, automatic saves, settings, licences (done on 2026-12-31)
4. Music and sounds (done on 2026-12-31)
5. Balancing in whole games (done on 2026-12-31)

- **Save games** have version 28. Older ones have reached no goal and own no wool.
- **A new good can change the whole world:** Giving the neighbours a random supply of wool drew one more random number per village, and five tests that rely on the course of a certain world failed. They now start without wool.
- **Watchtowers were not the reason for easy victories:** With the new buildings the test player lost 1 of 28 battles for its town instead of 16 of 34. Slower towers changed little (2 of 28), and without any towers it was 2 of 18. The towns had simply outgrown the armies, which were limited to 28 people and to the fighters of the kingdom.
- **Large towns are feared:** From 50 residents on kingdoms call up to twice as many people, at most 50.
- **The richest town came too early:** Two new years in a row were enough by the middle of the sixth year on average. Three are required now.
- **Drawing by scale:** The picture is always laid out for 1280 by 720 and scaled to the window, so that everything keeps its size on large screens.
- **Sounds nobody listened to:** Tests check that instruments are in tune, that nothing is silent, cut off or too loud, and that loops have no seam. How it sounds has to be judged by a person.

**Measured: large towns in grassland** (test player over eight years in the same 12 worlds, disasters on, militia only, no surrender)

| | Without the new buildings | With them |
|---|---|---|
| Worlds lost | 1 | 0 |
| Residents at the end, average of all worlds | 69 | 100 |
| Battles for the village won / lost | 16 / 20 | 20 / 10 |
| Residents who moved away | 122 | 15 |
| Worlds that became the richest town, average year | 6, year 7.5 | 11, year 6.8 |

**Measured: homelands with the new buildings** (same player, 12 worlds each)

| Homeland | Worlds lost | Residents at the end | Battles won / lost | Richest town |
|---|---|---|---|---|
| Grassland | 0 | 100 | 20 / 10 | 11 |
| Desert | 3 | 72 | 11 / 8 | 6 |
| Snow | 5 | 52 | 12 / 21 | 8 |

- **Performance:** 502 residents in a town of 158 buildings take 0.2 to 0.7 ms per tick on average on the development computer, depending on the run. The slowest tick took 25 ms. At the highest speed there are 20 ms for every tick.
- **Not measured:** The goals "your own kingdom" and "unite all realms". The test player conquers nothing, so only tests of the rules and one check in the real game cover them.

## Version 1.1: A livelier world and a new interface

1. Ground, paths, trees and plants (done on 2027-01-01)
2. Buildings, smoke, light, day and night (done on 2027-01-01)
3. Animals, weather and signs of life (done on 2027-01-01)
4. Theme, fonts and symbols (done on 2027-01-01)
5. Bar, tabs and all windows (done on 2027-01-01)
6. Checks and documentation (done on 2027-01-01)

- **Almost display only:** Apart from the shape of the mountains in new worlds, nothing in the rules has changed, save games still have version 28. Paths follow from the buildings alone, so a loaded game shows the same ones.
- **The ground is one picture:** A shader blends the terrain of neighbouring tiles, moves the water and colours everything by season.
- **Mountains with height:** They used to be small peaks on flat tiles. Now every stretch of cliffs becomes a landscape of peaks and crags that is drawn at a slant from the south, with light from the west and a shadow in the east. People and trees disappear behind it. Near stone and ore the slopes stay low, so that nothing useful is hidden.
- **A calm breeze:** At first every pixel followed the wind on its own, which looked restless. Now a tree moves as a whole, by less than one pixel at the top, and its neighbours almost together.
- **Mountains belong together:** Cliffs used to run through the mountains as a net of thin ridges. Now a new world gets one long and wide range with passes where it is narrow, plus a few large single mountains. Thin spots are removed, groups below 220 tiles disappear and small gaps are filled (`MountainRanges`). The terrain is part of the save game, so older worlds keep their old mountains. Because roads and village sites follow the terrain, the same seed now gives different neighbours.
- **Workplaces:** The top bar shows filled and all workplaces. The village tab lists them per kind of building, with jobs that are free, have nothing to do right now or are closed. A click goes to the building that needs someone most.
- **Fixed on the way:** Squads stationed in a village without food stayed one meal too long, because three days of food came out as 3.0000002.
- **Tests and the new worlds:** Some tests were tied to the old neighbours of world 42 and now pick a suitable village or world. In world 5 the careful trader earns only 36 gold in two and a half years instead of the 40 the test asks for, in seven other worlds 61 to 156. The test now uses world 3. The balancing tables of earlier versions come from the old worlds and were not measured again.
- **A pause stops everything:** Water, wind, clouds, smoke and animals have a time of their own that stands still with the game. A check compares two pictures taken two seconds apart.
- **Animals live where you look:** Deer, hares, ducks and butterflies only exist within the picture and cannot be hunted. The game of the hunters is still a number.
- **Things keep clear:** Flowers and small things leave room for buildings, paths and the camps of campaigns and bandits.
- **Tabs instead of a list:** The list at the right used to hold everything that was going on. Now squads are under troops, caravans and wars under realm, and only what is urgent appears by itself.
- **Sharp fonts:** Pixel fonts are only sharp at their own size. Text has 16 pixels, headings 24.
- **Sounds held up the picture:** Since 1.0 every long sound was computed when it was first played, which took about 33 ms and showed as a jerk. They are now prepared in the background at the start.

**Measured** (village of 35 residents and 39 buildings at 5x, without limiting the frame rate, development computer): 417 frames per second up close, 374 at half the size and 211 at the largest distance. In 36 seconds two frames took longer than 16.7 ms, the slowest 41 ms. Above the new mountain range it is 718 frames per second up close and 133 at the largest distance. A new world is ready in 2.2 to 2.9 seconds. Loading it again takes 0.3 to 0.4 seconds, because the pictures of the mountains are kept. Placing a building takes at most 14 ms.

**Not measured:** The frame rate in a town of several hundred residents with the new display.

### Clean-up: Folders by topic

1. `game` and the tests of the rules sorted into folders (done on 2027-01-02)
2. `Main` split by area (done on 2027-01-02)

- **By topic, not by file type:** Until now all 81 classes and 6 shader files of the presentation were in one folder. Now everything about buildings, for example, is in one place, including its shader. This follows the advice of the Godot documentation to keep together what belongs together. Folders are in lower case, C# files are named after their class.
- **Graphics stay in `assets`:** They are sorted by subject already, and several classes use the same sheets.
- **One namespace for the presentation:** A namespace such as `Crownless.World` would be confused with `Crownless.Simulation.World` all the time.
- **`Main` had 1314 lines and did almost everything.** It now has 275 and only puts things together, lets time pass and passes on mouse and keys. Each area of the game has a control of its own in `game/control`. What is selected used to be 13 separate fields and 13 parameters, now it is one `Selection`.
- **Nothing changes for players:** The rules and the save games are untouched.

### Envoys, kings and queens

- **The last missing graphics (2027-01-02):** Envoys and messengers have figures of their own, so the scroll above their heads is gone.
- **Rulers have a face:** The panels of a capital, your lord, a waiting envoy and a kingdom that offers an alliance show the king or queen beside the title. The picture follows from the name, so a ruler always looks the same and save games stay as they are.
