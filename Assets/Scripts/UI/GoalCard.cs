using System.Collections.Generic;

/// <summary>
/// The next goal in at most six words with a picture ("Harvest 500 kg", "Buy an animal"). The long text of the mission is
/// only shown on request (hold Alt / D-pad left, tap the goal on a phone).
/// </summary>
public static class GoalCard
{
    public struct Goal { public string icon, key; public Goal(string icon, string key) { this.icon = icon; this.key = key; } }

    // mission type -> picture and English Loc key ({0} = how much)
    private static readonly Dictionary<string, Goal> goals = new Dictionary<string, Goal>
    {
        { "startWell", new Goal("poi_well", "Start the well") }, { "care", new Goal("poi_greenhouse", "Do {0} greenhouse care actions") }, { "healthyGreenhouse", new Goal("poi_greenhouse", "Reach 3 stars in a greenhouse") },
        { "harvestKg", new Goal("crop_tomato", "Harvest {0} kg of vegetables") }, { "plantField", new Goal("seed_bag", "Plow and sow a field") }, { "harvestField", new Goal("crop_wheat", "Harvest {0} kg from the fields") },
        { "tractorPlow", new Goal("implement_plow", "Plow {0} fields") }, { "tractorWork", new Goal("vehicle_tractor", "Do {0} jobs by tractor") }, { "enterVehicle", new Goal("vehicle_pickup", "Get in the pickup") },
        { "loadKg", new Goal("warehouse", "Load {0} kg") }, { "deliverKg", new Goal("poi_market", "Sell {0} kg") }, { "completeContract", new Goal("contract", "Deliver one contract") },
        { "buyFeed", new Goal("shop_feed", "Buy animal feed") }, { "buyAnimal", new Goal("animal_sheep", "Buy an animal") }, { "collectProducts", new Goal("egg", "Collect from the pen crate") },
        { "cleanPen", new Goal("poi_barn", "Clean the pen, fill the trough") }, { "allHealthy", new Goal("poi_greenhouse", "Make all beds healthy") }, { "buyUpgrade", new Goal("plus", "Buy an upgrade") },
        { "earnMoney", new Goal("coins", "Earn {0} from sales") }, { "animalBorn", new Goal("animal_goat", "Get a newborn animal") }, { "reachDay", new Goal("calendar", "Reach day {0}") },
        { "animalTypes", new Goal("animal_cow", "Keep {0} kinds of animals") }, { "tractorHarvest", new Goal("vehicle_harvester", "Harvest {0} fields by machine") }, { "haveMoney", new Goal("money", "Have {0} in the bank") },
        { "craft_mud_brick", new Goal("shop_brick", "Make {0} mud bricks") }, { "build", new Goal("poi_home", "Build {0} parts") }, { "restFire", new Goal("shop_bench", "Rest by a fire") }, { "project_house", new Goal("poi_home", "Pay for the first room") },
        { "hire_driver", new Goal("worker", "Hire a driver") }, { "reach_marqab", new Goal("flag", "Go up to the watchtower") }, { "reach_barrage", new Goal("flag", "Go to the old barrage") }, { "buyVehicle", new Goal("vehicle_truck", "Buy a vehicle") },
        { "fieldJobDone", new Goal("poi_field", "Finish a field job") }, { "faza_done", new Goal("friends", "Call the neighbours for help") }, { "petSaluki", new Goal("animal_dog", "Pet your saluki") }, { "dailyQuestDone", new Goal("check", "Finish a daily quest") },
        { "reachHearts", new Goal("friends", "Reach {0} hearts") }, { "quizPassed", new Goal("search", "Pass a quiz") }, { "buySponsorItem", new Goal("poi_shop", "Buy a branded product") },
        { "plant_ful", new Goal("seed_bag", "Plant broad beans") }, { "harvest_ful", new Goal("shop_bowl", "Harvest {0} kg of beans") }, { "plant_okra", new Goal("seed_bag", "Plant okra") }, { "harvest_okra", new Goal("crop_generic", "Harvest {0} kg of okra") },
        { "hireWorker", new Goal("worker", "Hire a worker") }, { "buyLand", new Goal("poi_field", "Buy farmland") }, { "repayLoan", new Goal("loan", "Take and repay a loan") }, { "surviveDustStorm", new Goal("wind", "Survive a dust storm") },
        { "catchFish", new Goal("animal_fish", "Catch a fish") }, { "harvestTank", new Goal("animal_fish", "Harvest the fish tank") }, { "processBatch", new Goal("poi_workshop", "Finish one production batch") }, { "ownCamel", new Goal("animal_camel", "Buy a camel") },
        { "plant_berseem", new Goal("seed_bag", "Sow berseem") }, { "harvest_berseem", new Goal("crop_berseem", "Cut {0} kg of berseem") }, { "event_canal_turn", new Goal("poi_canal", "Wait for the canal water") },
        { "plant_rice", new Goal("seed_bag", "Plant rice") }, { "harvest_rice", new Goal("crop_rice", "Harvest {0} kg of rice") }, { "plant_cotton", new Goal("seed_bag", "Sow cotton in spring") }, { "harvest_cotton", new Goal("crop_cotton", "Pick {0} kg of cotton") },
        { "sell_cotton", new Goal("poi_market", "Sell {0} kg of cotton") }, { "plant_maize", new Goal("seed_bag", "Sow maize in summer") }, { "harvest_maize", new Goal("crop_maize", "Harvest {0} kg of maize") }, { "sell_rice", new Goal("poi_market", "Sell {0} kg of rice") },
        { "cropsPlantAlfalfa", new Goal("crop_alfalfa", "Plant alfalfa") }, { "cropsCurePest", new Goal("shop_pesticide", "Cure a pest") }, { "cropsRotate", new Goal("season", "Rotate crops on a field") }, { "cropsDateHarvest", new Goal("crop_dates", "Pick your first dates") },
        { "visitTown", new Goal("poi_town", "Drive to the town") }, { "sellAtTown", new Goal("poi_market", "Sell {0} kg in town") }, { "visitDealer", new Goal("poi_workshop", "Visit the dealer") }, { "buyWorldLand", new Goal("poi_field", "Buy a field nearby") }, { "fastTravel", new Goal("compass", "Fast travel once") },
        { "installSolar", new Goal("solar", "Buy solar panels") }, { "powerPositiveDays", new Goal("electricity", "Enough power for {0} days") }, { "installEfficientIrrigation", new Goal("irrigation", "Install drip irrigation") },
    };
    public static IEnumerable<KeyValuePair<string, Goal>> All => goals;

    /// <summary>The short goal of a mission (translated, not shaped); an unknown kind of mission shows its title.</summary>
    public static string Text(MissionDef m, out string icon)
    {
        Goal g;
        if (m == null) { icon = "flag"; return ""; }
        if (string.IsNullOrEmpty(m.type) || !goals.TryGetValue(m.type, out g)) { icon = "flag"; return MissionManager.Title(m); }
        icon = g.icon;
        string key = m.type == "startWell" && Regions.IsEgypt ? "Start the pump" : g.key;
        return Loc.Raw(key).Replace("{0}", m.target.ToString("N0"));
    }
}
