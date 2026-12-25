#!/usr/bin/env python3
"""Source of Assets/Resources/Data/Realism/prices.json and of the price pages of REALISM.md.
Row: id | najd price,min,max | delta price,min,max | source keys | English | Arabic. '-' = not sold on that map.
Prices in riyal (Najd) and pounds (Delta). Source keys: see SRC; 'est' = own estimate, no source found.
Usage: make_prices.py <repo root> [REALISM.md]"""
import json, sys, os, re
SRC = {
 "G": ("GASTAT average prices Feb 2026", "https://www.stats.gov.sa/documents/d/guest/average-prices-of-goods-and-services-february-2026-ar-en-3-pdf"),
 "W": ("GFSA wheat payments, Sabq 6 Oct 2026", "https://sabq.org/article/sl90rp6"),
 "D": ("Aramco fuel prices from 1 Jan 2026, Attaqa", "https://attaqa.net/2026/01/01/%d8%a3%d8%b3%d8%b9%d8%a7%d8%b1-%d8%a7%d9%84%d9%88%d9%82%d9%88%d8%af-%d9%81%d9%8a-%d8%a7%d9%84%d8%b3%d8%b9%d9%88%d8%af%d9%8a%d8%a9-%d8%a8%d8%b9%d8%af-%d8%b2%d9%8a%d8%a7%d8%af%d8%a9-%d8%a7%d9%84%d8%af-2/"),
 "H": ("Hilux double cab 2026 price range, Almuraba", "https://www.almuraba.net/japanese-cars/toyota/hilux/2026-hilux-dc/"),
 "T": ("MF 290 / 385 dealer adverts in the Gulf, Dubicars", "https://www.dubicars.com/2025-massey-ferguson-290-perkins-ad4248-4-cyl-diesel-41-l-880233.html"),
 "EW": ("Egypt cabinet wheat price 2 Dec 2026, Bnok24", "https://bnok24.com/2026/12/%D8%A7%D9%84%D8%AD%D9%83%D9%88%D9%85%D8%A9-%D8%AA%D8%B1%D9%81%D8%B9-%D8%B3%D8%B9%D8%B1-%D8%AA%D9%88%D8%B1%D9%8A%D8%AF-%D8%A3%D8%B1%D8%AF%D8%A8-%D8%A7%D9%84%D9%82%D9%85%D8%AD-%D8%A7%D9%84%D9%85%D8%AD"),
 "EO": ("Obour wholesale market 22 Dec 2026, Masrawy", "https://www.masrawy.com/news/news_economy/details/2026/12/22/3097617"),
 "EF": ("Feed and grain prices 6 Nov 2026, Al Mal", "https://almalnews.com/2145576/أسعار-الأعلاف-اليوم-الجمعة-6-نوفمبر-2026/"),
 "EL": ("Live animal prices 1 Dec 2026, Banker", "https://www.banker.news/163797"),
 "EH": ("Price per head 2026, Al-Ain", "https://al-ain.com/article/prices-sacrificial-animals-egypt-2026"),
 "ES": ("Fertiliser prices 10 Nov 2026, Ahram Gate", "https://gate.ahram.org.eg/News/5981753.aspx"),
 "ED": ("Fuel prices 10 Dec 2026, Banker (headline)", "https://www.banker.news/165512"),
 "ER": ("Land rent and sale per feddan Nov 2025, Al Arabiya", "https://www.alarabiya.net/aswaq/exclusive/2025/11/24/%D8%A7%D9%84%D9%81%D8%AF%D8%A7%D9%86-%D9%88%D8%B5%D9%84-125-%D8%A7%D9%84%D9%81-%D8%AC%D9%86%D9%8A%D9%87-%D8%A7%D8%B1%D9%82%D8%A7%D9%85-%D8%B5%D8%A7%D8%AF%D9%85%D8%A9-%D9%84%D8%A7%D8%B3%D8%B9%D8%A7%D8%B1-%D8%A7%D9%8A%D8%AC%D8%A7%D8%B1%D8%A7%D8%AA-%D8%A7%D9%84%D8%A7%D8%B1%D8%A7%D8%B6%D9%8A-%D8%A7%D9%84%D8%B2%D8%B1%D8%A7%D8%B9%D9%8A%D8%A9-%D9%81%D9%8A-%D9%85%D8%B5%D8%B1"),
 "EC": ("Cotton, rice, beans 11 Dec 2026, Sada El Balad", "https://elbalad.news/7213287"),
 "EP": ("Wheat costs and yield per feddan 14 May 2026, Masrawy", "https://www.masrawy.com/news/news_egypt/details/2026/5/14/2987824"),
 "C": ("Buraydah date carnival, per 3 kg box, 25 Aug 2026, Capsula", "https://www.capsulaa.sa/%D8%A7%D9%84%D8%A7%D9%82%D8%AA%D8%B5%D8%A7%D8%AF/%D8%A3%D8%B3%D8%B9%D8%A7%D8%B1-%D8%A7%D9%84%D8%AA%D9%85%D9%88%D8%B1-%D9%81%D9%8A-%D9%83%D8%B1%D9%86%D9%81%D8%A7%D9%84-%D8%A8%D8%B1%D9%8A%D8%AF%D8%A9-%D8%A7%D9%84%D8%AF%D9%88%D9%84%D9%8A-%D8%AA%D8%AA%D8%B5%D8%AF%D8%B1%D9%87%D8%A7-%D8%A7%D9%84%D8%B3%D9%83%D8%B1%D9%8A-%D9%88%D8%B3%D8%B7-%D9%85%D8%A8%D9%8A%D8%B9%D8%A7%D8%AA-%D8%AA%D8%AA%D8%AC%D8%A7%D9%88%D8%B2-98-%D9%85%D9%84%D9%8A%D9%88%D9%86-%D8%B1%D9%8A%D8%A7%D9%84/"),
 "EFI": ("Obour fish market 22 Dec 2026, Masrawy", "https://www.masrawy.com/news/news_economy/details/2026/12/22/3097630"),
 "EK": ("Loose milk, Cabinet price portal, 5 Oct 2026, Cairo24 (retail)", "https://www.cairo24.com/2505742"),
 "ESD": ("Ministry of Agriculture seed prices, 5 Apr 2026, Banker (seed rate per feddan is an estimate)", "https://banker.news/132452"),
 "EU": ("Fertiliser prices 28 Nov 2026, Banker", "https://www.banker.news/163407"),
 "EMW": ("Private-sector minimum wage 8,500 a month from 2027, The National, 18 Nov 2026 (day rate derived)", "https://thenationalnews.com/business/economy/2026/11/18/egypt-raises-minimum-wage-but-millions-of-workers-tell-a-different-story"),
 "est": ("estimate", ""),
}
ROWS = """
# goods: farm gate, per kg / litre / piece
good.crops|3,2,7.4|12,8,22|G EO|Greenhouse vegetables|خضار بيوت محمية
good.milk|3.5,2.5,6|28,20,40|G EK est|Milk, litre|حليب
good.wool|4,2,8|25,12,45|est|Raw wool|صوف
good.eggs|0.6,0.4,0.7|5,4,6.5|G est|Egg|بيضة
good.wheat|1.55,1.5,1.7|19,18.3,19|W EW|Wheat|قمح
good.potato|2,1.2,4|11,7,18|G EO|Potatoes|بطاطس
good.onion|1.8,1,3.6|13,8,23|G EO|Onions|بصل
good.watermelon|1.5,0.8,3.7|7,4,12|G est|Watermelon|حبحب
good.tomato|2.3,1.2,4.5|10,6,17.5|G EO|Tomatoes|طماطم
good.alfalfa|1.3,0.9,1.8|-|G|Alfalfa hay (30 SAR a bale)|برسيم
good.sorghum|2.4,1.8,3.5|-|G|Sorghum|ذرة رفيعة
good.millet|2.2,1.6,3.1|-|G|Millet|دخن
good.dates|8,4,15|20,10,40|G est|Dates|تمر
good.dates_sukkari|12,6,25|-|C|Sukkari dates|سكري
good.dates_khalas|10,6,15.6|-|G|Khalas dates|خلاص
good.dates_ajwa|30,20,60|-|est|Ajwa dates|عجوة
good.packed_dates|18,12,30|45,30,80|G est|Packed dates|تمور معبأة
good.olives|6,4,12|35,20,60|est|Olives|زيتون
good.pomegranate|7,4,13.9|18,10,30|G est|Pomegranates|رمان
good.grapes|8,4,14.8|22,12,40|G est|Grapes|عنب
good.lemons|5,3,9.1|18,12,27|G EO|Lemons|ليمون
good.orange|-|11,8,15|EO|Oranges|برتقال
good.mango|-|28,15,60|est|Mangoes|مانجو
good.guava|-|15,8,25|est|Guavas|جوافة
good.laban|5,3,8|35,25,50|est|Laban|لبن
good.cheese|28,18,45|160,110,230|G est|Cheese|جبن
good.flour|2.6,2.3,3.1|24,20,30|G est|Flour|دقيق
good.juice|8,5,14|35,20,60|G est|Juice, litre|عصير
good.camel_milk|12,8,20|-|est|Camel milk|حليب نوق
good.goat_milk|8,5,15|30,20,45|est|Goat milk|حليب ماعز
good.honey|220,150,400|250,180,450|est|Honey (sidr / clover)|عسل
good.squab|14,10,25|90,65,130|est|Squab|زغاليل
good.manure|0.2,0.1,0.4|1,0.4,2|est|Manure|سماد بلدي
good.fish_tilapia|14,10,20|75,60,95|EFI est|Tilapia|بلطي
good.fish_catfish|12,8,18|60,45,85|est|Catfish|قرموط
good.fish_carp|11,8,16|45,35,65|est|Carp|كارب
good.fish_mullet|-|120,90,180|EFI|Grey mullet|بوري
good.fish_hamour|57,50,75|-|G|Hamour (Gulf fish, town only)|هامور
good.fish_najil|75,60,110|-|est|Najil (Red Sea fish, town only)|ناجل
good.truffles|120,60,300|-|est|Desert truffles|فقع
good.khuzama|25,15,50|-|est|Khuzama|خزامى
good.khobeza|-|12,6,20|est|Mallow|خبيزة
good.olive_oil|35,25,60|260,200,350|G est|Olive oil, litre|زيت زيتون
good.tomato_paste|9,6,14|55,35,85|est|Tomato paste|صلصة
good.rice|-|18,15,22|EC est|Paddy rice|أرز شعير
good.white_rice|-|27.9,24,33|EC|White rice|أرز أبيض
good.cotton|-|55,45,75|EC est|Seed cotton|قطن زهر
good.cotton_lint|-|120,109,135|EC|Ginned cotton (6,000 a qintar)|قطن محلوج
good.maize|-|14.5,13,15.3|EF|Maize|درة شامي
good.berseem|-|1.3,0.7,2.2|est|Berseem, fresh|برسيم
good.ful|-|42,33,53|EC|Broad beans|فول
good.garlic|-|30,18,60|est|Garlic|توم
good.okra|-|28,15,50|est|Okra|بامية
good.rose|40,25,90|100,60,180|est|Roses|ورد
good.jasmine|-|130,80,220|est|Jasmine|ياسمين
good.straw|0.7,0.4,1|4.5,3,8|G est|Straw|تبن
good.silage|0.45,0.3,0.7|3.2,2.4,4.5|est|Silage|سيلاج
good.craft_mat|35,20,60|130,80,220|est|Woven mat|حصير
good.craft_basket|30,20,50|90,60,150|est|Palm basket|زبيل
good.craft_clay_jar|40,25,70|120,70,200|est|Clay jar|جرة
good.craft_cloth|150,90,300|450,250,800|est|Woven cloth|قماش سدو
good.craft_lantern|120,80,220|500,300,900|est|Copper lantern|فانوس
good.craft_coffee_pot|180,100,350|400,200,700|est|Coffee pot|دلة
good.craft_date_syrup|22,15,35|90,60,140|est|Date syrup|دبس
# animals, per head
animal.chicken|45,30,60|190,130,260|est|Laying hen|دجاجة
animal.sheep|1880,1340,2100|12500,7000,15000|G EH|Sheep|خروف
animal.goat|1220,900,1500|7000,5000,12000|G EH|Goat|ماعز
animal.cow|9500,7000,14000|90000,45000,110000|EL EH est|Cow|بقرة
animal.camel|12000,7000,25000|-|est|Camel|ناقة
animal.buffalo|-|95000,75000,130000|EL|Buffalo (170 a kg live)|جاموسة
animal.donkey|-|14000,8000,25000|est|Donkey|حمار
feed|66,60,75|720,640,840|G EF|Feed, 40 kg|علف 40 كجم
# seed for one dunam (1,000 m2)
seed.wheat|60,45,90|380,250,500|EP est|Wheat seed|بذور قمح
seed.potato|750,500,1100|6000,4500,9000|est|Seed potatoes|تقاوي بطاطس
seed.onion|200,120,400|900,500,1500|est|Onion sets|شتلات بصل
seed.watermelon|170,80,350|900,500,1800|est|Watermelon seed|بذور حبحب
seed.tomato|450,300,900|2200,1200,4000|est|Tomato seedlings|شتلات طماطم
seed.alfalfa|110,70,160|-|est|Alfalfa seed|بذور برسيم
seed.sorghum|40,25,70|-|est|Sorghum seed|بذور ذرة رفيعة
seed.millet|30,18,60|-|est|Millet seed|بذور دخن
seed.rice|-|450,300,700|ESD est|Rice seedlings|شتلات أرز
seed.cotton|-|350,200,600|est|Cotton seed|بذرة قطن
seed.berseem|-|600,350,900|est|Berseem seed|تقاوي برسيم
seed.maize|-|450,300,700|ESD est|Maize seed|تقاوي درة
seed.ful|-|800,500,1200|est|Bean seed|تقاوي فول
seed.garlic|-|3300,2000,5000|est|Garlic cloves|تقاوي توم
seed.okra|-|450,250,800|est|Okra seed|بذور بامية
tree.palm_sukkari|350,150,600|-|est|Sukkari offshoot|فسيلة سكري
tree.palm_khalas|250,120,450|-|est|Khalas offshoot|فسيلة خلاص
tree.palm_ajwa|600,300,1000|-|est|Ajwa offshoot|فسيلة عجوة
tree.palm_zaghloul|-|900,500,1500|est|Zaghloul offshoot|فسيلة زغلول
tree.olive|60,25,150|-|est|Olive sapling|شتلة زيتون
tree.pomegranate|50,25,120|180,80,350|est|Pomegranate sapling|شتلة رمان
tree.grape|35,15,80|120,60,250|est|Grape vine|شتلة عنب
tree.lemon|65,30,150|200,100,400|est|Lemon sapling|شتلة ليمون
tree.orange|-|180,90,350|est|Orange sapling|شتلة برتقال
tree.mango|-|350,150,700|est|Mango sapling|شتلة مانجو
tree.guava|-|150,70,300|est|Guava sapling|شتلة جوافة
# fertiliser, sprays
amend.urea|95,70,130|1230,290,1300|ES EU est|Urea, 50 kg (free market; co-op 290 a bag)|يوريا
amend.superphosphate|75,50,110|420,250,650|est|Superphosphate, 50 kg|سوبر فوسفات
amend.potash|160,110,220|1050,900,1400|ES est|Potassium sulphate, 50 kg|سلفات بوتاسيوم
amend.compost|14,8,25|90,50,160|est|Compost bag|كمبوست
amend.gypsum|20,12,35|120,70,200|est|Gypsum bag|جبس زراعي
amend.sulfur|45,30,70|450,250,700|est|Sulphur bag|كبريت
amend.lime|25,15,40|150,80,250|est|Lime bag|جير
amend.herbicide|65,40,110|450,250,800|est|Herbicide, litre|مبيد أعشاب
amend.mulch|16,12,20|110,70,180|G est|Straw bale|بالة تبن
cure.fertilizer|150,110,200|1300,1100,1600|ES est|NPK, 50 kg|سماد مركب
cure.manure|15,8,25|100,60,270|ES est|Manure bag|سماد بلدي
cure.pesticide|70,45,120|400,250,700|est|Pesticide|مبيد
cure.neem|85,50,130|350,200,600|est|Neem oil|زيت النيم
cure.ladybugs|120,70,200|900,500,1500|est|Ladybirds|دعسوقة
cure.weevil_trap|75,45,120|350,200,600|est|Palm weevil trap|مصيدة سوسة
kit|60,30,120|300,150,600|est|Soil test kit|فحص تربة
locust|180,100,350|900,500,1600|est|Locust spray|مبيد جراد
# water and energy
fuel|1.79,1.79,1.79|22.5,22.5,22.5|D ED|Diesel, litre|ديزل
power.kwh|0.18,0.16,0.2|2.2,1.6,2.9|est|Electricity for farms, kWh|كهرباء
power.export|0.07,0.05,0.1|1.2,0.8,1.8|est|Solar surplus, kWh|فائض شمسي
water.tanker|12,8,20|45,25,80|est|Tanker water, m3|وايت ماء
water.tse|0.5,0.3,1.5|1,0.5,3|est|Treated water, m3|مياه معالجة
util.grid1|9000,5000,15000|60000,35000,110000|est|Grid connection 50 kW|توصيل كهرباء
util.grid2|22000,12000,40000|150000,90000,260000|est|Grid connection 100 kW|توصيل كهرباء
util.solar|26000,18000,38000|290000,200000,420000|est|Solar 10 kW|ألواح شمسية
util.wind|32000,20000,50000|340000,220000,520000|est|Wind turbine 5 kW|توربين هواء
util.biogas|38000,22000,60000|180000,100000,320000|est|Biogas digester|غاز حيوي
util.generator|24000,15000,38000|320000,200000,480000|est|Generator 30 kW|مولد
util.deepwell|180000,120000,300000|260000,150000,450000|est|Deep well with pump|بئر عميقة
util.tank|14000,8000,22000|110000,60000,180000|est|Water tank 50 m3|خزان
util.tse|18000,10000,35000|60000,30000,120000|est|Treated water line|خط مياه معالجة
source.Well|42000,25000,65000|65000,40000,110000|est|Tube well (Najd 120 m, Delta 35 m)|بئر
source.DeepWell|180000,120000,300000|260000,150000,450000|est|Deep well|بئر عميقة
source.Canal|9000,5000,15000|32000,18000,60000|est|Canal intake pump|ماكينة ري
source.Tank|14000,8000,22000|110000,60000,180000|est|Tank 50 m3|خزان
source.Sensor|450,250,900|3500,1800,7000|est|Moisture sensor|حساس رطوبة
source.Junction|40,20,80|250,120,500|est|Valve|محبس
emitter.Pivot|30000,20000,45000|-|est|Pivot, centre and pump panel|رشاش محوري
emitterm.Pivot|1500,1000,2200|-|est|Pivot, one metre of arm (30 stands for 95 m)|متر رشاش
emitter.Linear|45000,30000,65000|420000,280000,650000|est|Linear sprinkler|رشاش خطي
emitterm.Linear|1500,1000,2200|14000,9000,21000|est|Linear, one metre|متر رشاش خطي
emitter.Sprinkler|1600,900,2800|11000,6000,20000|est|Sprinkler set for 2.5 dunams|رشاشات ثابتة
emitter.Drip|900,500,1500|5000,2500,9000|est|Drip head unit|رأس تنقيط
emitterm.Drip|22,14,35|130,80,220|est|Drip lines (1,500 to 2,500 a dunam)|خطوط تنقيط
emitter.Flood|700,300,1500|2500,1200,5000|est|Flood gate|بوابة غمر
engine.Solar|14000,9000,20000|150000,100000,220000|est|Solar pump 5 kW|مضخة شمسية
engine.Diesel|6500,4000,11000|45000,28000,80000|est|Diesel pump|مضخة ديزل
pipe.50|6,4,10|45,28,75|est|Pipe 50 mm, metre|ماسورة 50
pipe.75|11,7,17|85,55,140|est|Pipe 75 mm|ماسورة 75
pipe.110|21,14,32|165,110,270|est|Pipe 110 mm|ماسورة 110
pipe.160|42,28,65|330,210,520|est|Pipe 160 mm|ماسورة 160
# land and labour
land.dunam|20000,8000,60000|400000,357000,476000|ER est|Farm land, dunam (Delta 1.5 to 2 M a feddan)|أرض، دونم
wage.fieldhand|90,70,130|300,200,400|EMW est|Field hand, day|عامل حقل
wage.ghworker|100,75,140|320,220,420|EMW est|Greenhouse worker, day|عامل بيوت محمية
wage.herder|80,60,120|280,180,380|est|Herder, day|راعي
wage.driver|130,90,180|420,300,600|est|Driver, day|سائق
# machines; used machines are priced as used
veh.motorbike|4500,3000,9000|45000,28000,75000|est|Motorbike|دراجة نارية
veh.tuktuk|-|110000,70000,170000|est|Tuk-tuk, used|توك توك
veh.sedan_old|14000,8000,20000|110000,60000,180000|est|Old sedan, used|سيارة قديمة
veh.trailer_flat|9500,6000,16000|80000,50000,130000|est|Farm trailer|مقطورة
veh.pickup_double|58000,40000,189900|420000,300000,1900000|H est|Double cab pickup, used (new from 120,865)|ونيت غمارتين مستعمل
veh.microbus|62000,40000,110000|480000,320000,1300000|est|Microbus, used|ميكروباص
veh.sedan_family|52000,35000,95000|550000,380000,1100000|est|Family sedan, used|سيارة عائلية
veh.truck_half|75000,50000,130000|680000,450000,1800000|est|Light truck, used|دينا مستعملة
veh.suv|110000,70000,260000|1400000,900000,2600000|est|Desert SUV, used|جيب
veh.combine|190000,120000,650000|1700000,1100000,6000000|est|Combine, used|حصادة مستعملة
impl.Plow|6500,4000,11000|55000,32000,95000|est|Plough|محراث
impl.Seeder|22000,12000,45000|130000,80000,260000|est|Seed drill, used|بذارة
impl.Harvester|60000,35000,110000|350000,220000,700000|est|Tractor harvester, used|حصادة جرار
impl.Cultivator|7500,4500,13000|40000,25000,75000|est|Cultivator|عزاقة
impl.Spreader|4500,2800,8500|45000,28000,85000|est|Fertiliser spreader|نثارة سماد
impl.Sprayer|7000,4500,14000|60000,35000,110000|est|Sprayer 600 l|رشاشة
impl.Roller|6000,3500,10000|35000,20000,65000|est|Roller|مدحلة
impl.Mulcher|11000,7000,20000|90000,55000,160000|est|Mulcher|فرامة
impl.Mower|9500,6000,18000|75000,45000,140000|est|Mower|محشة
impl.Baler|42000,25000,85000|420000,250000,850000|est|Baler, used|مكبس
ballast.0|1400,800,2500|11000,6000,20000|est|Front weights|أوزان
ballast.1|2400,1500,4000|19000,11000,34000|est|Wheel weights|أوزان
truck.0|6500,4000,12000|55000,30000,100000|est|Truck sides and springs|تقوية الشاحنة
truck.1|14000,9000,25000|120000,70000,220000|est|Longer bed and rear axle|صندوق أطول
paint|1800,1000,3500|14000,8000,28000|est|Paint|رش
wheels|2400,1400,5000|22000,12000,42000|est|Wheels|جنوط وكفرات
tow|250,150,450|1500,800,3000|est|Tow truck|سطحة
# animal house, vet, fish, bees
medicine|120,60,250|600,300,1200|est|Medicine|دواء
vet|250,150,450|900,500,2000|est|Vet visit|بيطري
shade|9000,5000,16000|55000,30000,100000|est|Shade roof|مظلة
fans|7500,4500,14000|60000,35000,110000|est|Fans and mist|مراوح
hive|450,300,800|2800,1800,5000|est|Bee hive with bees|خلية نحل
dovecote|6000,3500,11000|45000,25000,90000|est|Pigeon tower|برج حمام
pigeon|60,35,120|350,200,650|est|Pair of pigeons|جوز حمام
fingerling|120,60,220|700,400,1300|est|100 tilapia fingerlings|زريعة بلطي
rod.0|90,50,180|450,250,900|est|Fishing rod|سنارة
rod.1|350,200,700|2200,1200,4500|est|Carbon rod|سنارة كربون
bait.0|12,8,25|60,30,120|est|Worms|طعم دود
bait.1|25,15,45|120,70,220|est|Shrimp|طعم روبيان
# buildings and processing
proc.proc_dates|40000,20000,160000|330000,180000,1300000|est|Date packing line|تعبئة تمور
proc.proc_dairy|32000,18000,130000|230000,130000,900000|est|Small dairy|معمل ألبان
proc.proc_mill|28000,15000,110000|190000,100000,800000|est|Flour mill|مطحنة
proc.proc_juice|20000,10000,80000|140000,80000,600000|est|Juice press|معصرة عصير
proc.proc_olive|38000,22000,140000|320000,180000,1200000|est|Olive press|معصرة زيتون
proc.proc_tomato|25000,12000,120000|170000,90000,900000|est|Tomato paste plant|مصنع صلصة
proc.proc_gin|-|420000,220000,1500000|est|Small cotton gin|محلج
proc.proc_rice|-|200000,110000,750000|est|Rice huller|مضرب رز
procday.proc_dates|180,100,300|900,500,1500|est|Packing house, day|تشغيل
procday.proc_dairy|200,120,350|1000,600,1700|est|Dairy, day|تشغيل
procday.proc_mill|150,90,260|800,450,1400|est|Mill, day|تشغيل
procday.proc_juice|130,80,230|700,400,1200|est|Juice press, day|تشغيل
procday.proc_olive|170,100,300|900,500,1500|est|Olive press, day|تشغيل
procday.proc_tomato|160,90,280|850,500,1400|est|Paste plant, day|تشغيل
procday.proc_gin|-|1100,600,1900|est|Gin, day|تشغيل
procday.proc_rice|-|800,450,1400|est|Huller, day|تشغيل
grow.0|4500,2500,8000|35000,20000,65000|est|Greenhouse climate step 1|تحسين البيت المحمي
grow.1|12000,7000,22000|90000,50000,170000|est|Greenhouse climate step 2|تحسين البيت المحمي
grow.2|28000,16000,50000|210000,120000,400000|est|Greenhouse climate step 3|تحسين البيت المحمي
mat.palm_trunk|40,20,80|250,120,450|est|Palm trunk|جذع نخل
mat.palm_frond|2,1,4|10,5,20|est|Palm frond|سعف
mat.reed|1,0.5,3|4,2,10|est|Reeds|قصب
mat.rope|5,3,10|30,15,60|est|Rope|حبل
mat.clay|1,0.5,2|4,2,8|est|Clay|طين
mat.straw|1,0.5,2|5,3,8|G est|Straw|تبن
mat.mud_brick|1,0.5,2|4,2,8|est|Mud brick|لبن
mat.stone|3,1.5,6|15,8,30|est|Stone|حجر
mat.gravel|1,0.5,2|6,3,12|est|Gravel|حصى
mat.fired_brick|1.5,0.8,2.5|5,2,8|G est|Fired brick (Najd: 15 cm block 1.68)|طوب أحمر
mat.lime|16,10,25|70,40,120|G est|Gypsum plaster bag (cement 15.8)|جبس
mat.wood_plank|28,18,45|220,130,350|G est|Plank (1,524 a m3)|لوح خشب
mat.cloth|25,15,45|120,70,220|est|Cloth, metre|قماش
mat.wool|8,4,15|40,20,70|est|Wool|صوف
mat.iron|28,20,40|320,220,450|G est|Steel bar 12 mm (2,627 a t)|سيخ حديد
mat.glass|45,25,80|320,180,550|est|Glass pane|زجاج
mat.copper|55,40,80|650,450,900|est|Copper bar|نحاس
"""
MONEY = [
 # start = cash of a new farmer, manager, from scratch; reward / cost = what 1 riyal of the first version is worth in rewards / in things without a price row
 dict(id="najd", reward=5.0, cost=1.5, startNew=6000, startManager=150000, startScratch=1500, interest=0.0, loans=[25000, 75000, 200000], loanFloor=30000, landRent=0.02),
 dict(id="nile_delta", reward=30.0, cost=9.0, startNew=60000, startManager=1500000, startScratch=15000, interest=0.0025, loans=[200000, 600000, 1500000], loanFloor=250000, landRent=0.012),
]
# names that differ by map
NAMES = {
 "animal.sheep": ("Najdi sheep", "خروف نجدي", "Rahmani sheep", "خروف رحماني"),
 "animal.goat": ("Ardi goat", "ماعز عارضي", "Baladi goat", "معزة بلدي"),
 "animal.cow": ("Dairy cow", "بقرة حلوب", "Baladi cow", "بقرة بلدي"),
 "animal.camel": ("Majaheem camel", "ناقة مجاهيم", "", ""),
 "good.honey": ("Sidr honey", "عسل سدر", "Clover honey", "عسل برسيم"),
 "good.dates": ("Dates", "تمر", "Dates (Zaghloul)", "بلح زغلول"),
 "good.watermelon": ("Watermelon", "حبحب", "Watermelon", "بطيخ"),
 "good.laban": ("Laban", "لبن", "Rayeb milk", "لبن رايب"),
 "good.milk": ("Milk", "حليب", "Milk", "لبن"),
}
def parse():
    out, group = [], ""
    for l in ROWS.strip().split("\n"):
        if l.startswith("#"): group = l[1:].strip(); continue
        i, n, d, s, en, ar = l.split("|")
        f = lambda t: [] if t == "-" else [float(x) for x in t.split(",")]
        out.append(dict(id=i, najd=f(n), delta=f(d), src=s, en=en, ar=ar, group=group))
    return out
def num(v): return int(v) if float(v).is_integer() else v
def main():
    root = sys.argv[1]; rows = parse()
    for r in rows:
        for k in ("najd", "delta"):
            v = r[k]
            assert not v or (len(v) == 3 and v[1] <= v[0] <= v[2]), r
        for s in r["src"].split(): assert s in SRC, r
    items = []
    for r in rows:
        o = dict(id=r["id"], najd=[num(x) for x in r["najd"]], delta=[num(x) for x in r["delta"]], src=r["src"])
        if r["id"] in NAMES: o["najdEn"], o["najdAr"], o["deltaEn"], o["deltaAr"] = NAMES[r["id"]]
        items.append(o)
    p = os.path.join(root, "Assets/Resources/Data/Realism"); os.makedirs(p, exist_ok=True)
    with open(os.path.join(p, "prices.json"), "w", encoding="utf-8") as f:
        f.write('{\n "notes": "Made by Tools/realism/make_prices.py: edit there. [price, lowest, highest] real prices of 2026, najd in riyal, delta in pounds; empty = not sold on that map. Sources and estimates: plan/REALISM.md. landScale: one square metre of field on the map stands for so many real ones (seed, fertiliser, water, harvest and pay alike).",\n "landScale": 10,\n "money": ' + json.dumps(MONEY) + ',\n "items": [\n')
        f.write(",\n".join("  " + json.dumps(o, ensure_ascii=False) for o in items)); f.write("\n ]\n}\n")
    if len(sys.argv) > 2:
        md = open(sys.argv[2], encoding="utf-8").read(); cut = md.find("## 6. Prices"); md = md if cut < 0 else md[:cut]
        fm = lambda v: "-" if not v else f"{num(v[0]):,} ({num(v[1]):,} to {num(v[2]):,})"
        o = ["## 6. Prices (price used, lowest to highest seen; 2026)", "", "| Thing | Najd SAR | Delta EGP | Src |", "|---|---|---|---|"]
        g = None
        for r in rows:
            if r["id"].startswith(("pipe.", "procday.", "ballast", "grow.", "rod.", "bait.", "mat.", "source.Sensor", "source.Junction", "paint", "wheels", "util.")) or r["id"] in ("kit", "locust"): continue
            if r["group"] != g: g = r["group"]; o.append(f"| **{g}** | | | |")
            o.append(f"| {r['en']} | {fm(r['najd'])} | {fm(r['delta'])} | {r['src'].replace(' ', ', ')} |")
        o += ["", "Small things (pipes, materials, paint, bait) are in `Tools/realism/make_prices.py` with ranges too.", "", "Price sources: " + "; ".join(f"{k} = [{v[0]}]({v[1]})" for k, v in SRC.items() if v[1]) + ". est = estimate."]
        open(sys.argv[2], "w", encoding="utf-8").write(md + "\n".join(o) + "\n")
    print(len(items), "rows,", sum("est" == r["src"] for r in rows), "estimates only")
main()
