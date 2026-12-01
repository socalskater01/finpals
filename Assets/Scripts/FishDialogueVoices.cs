using System;
using System.Collections.Generic;

// Private immutable, reviewed pairs in Neutral/Bold/Shy/Social/Independent/Curious order.
public static class FishDialogueVoices
{
    static readonly string[] Rows = {
        "Hello there.|Oh, hello.|There you are!|Hello, you.|Oh. Hi.|Hello...|Nice to have you here.|Hello, swimming buddy.|Hello.|Back again?|Who's here? Oh, you.|What brings you over?",
        "Good to see you.|You're here!|Look who's back!|Happy you're here.|You came back.|It's nice seeing you.|I like having you here.|There you are again.|Good. You're here.|Nice to see you again.|What shall we see today?|Back for another look?",
        "A little food, please?|A snack sounds nice.|Ready for a snack.|Food time, perhaps?|Could I have a little?|A small snack, please?|Got a snack for me?|Any snacks to share?|I could eat.|Ready for a bite.|What's for lunch?|What might my next snack be?",
        "My tummy feels empty.|I'm very hungry.|I really need food.|Time for a proper meal.|I'm quite hungry now.|Please, a little food soon?|Could you feed me soon?|My tummy needs your help.|Really need a meal.|Very hungry now.|Where's a good bite?|Could food be coming soon?",
        "Feeling sleepy.|I could use a rest.|Ready for a rest.|Sleep sounds good.|A little rest, maybe.|Getting sleepy...|A quiet moment together?|I'll be quieter for a bit.|Rest sounds nice.|Time to slow down.|Is it resting time?|Where's a quiet spot?",
        "A little quiet, please.|I need a calm moment.|I need some quiet.|A calmer moment, please.|Please be gentle.|A bit much...|Could we keep things calm?|Gentle company, please.|Need a quiet moment.|Some space would help.|Can it be quieter?|Where's somewhere calm?",
        "Thanks for the food.|That was a nice bite.|Lovely snack!|Just the bite I needed.|Thank you for that.|That was nice.|Thanks for feeding me.|A snack from you. Lovely.|Good bite. Thanks.|That hit the spot.|What a nice little bite.|That was an interesting snack.",
        "Thanks for being gentle.|That helped me settle.|That's better. Thanks.|A gentler moment. Good.|That helped. Thank you.|Gentle is nice.|Thanks for calming me.|I like your gentle touch.|Better now. Thanks.|That helped.|Gentle makes a difference.|That felt calmer.",
        "That surprised me.|Easy there, please.|Whoa, that startled me.|A gentler touch, please.|Oh! A bit sudden.|That startled me...|You surprised me there.|Easy, swimming buddy.|Too sudden for me.|That was a surprise.|What was that?|Such a sudden surprise.",
        "Something caught my eye.|There's something over there.|That caught my eye.|Something worth a look.|Oh, what's that?|Something over there...|See that thing nearby?|Something for us to notice.|Something nearby.|That stands out.|What is that thing?|What's over there?",
        "That looks interesting.|What's that thing?|Now that's interesting.|Worth a closer look.|I wonder what that is.|Could I look a little?|Have you noticed that thing?|What do you think that is?|Interesting little thing.|That has my attention.|What could that thing be?|What's curious about that shape?",
        "I like that fish's company.|Nice having that fish nearby.|That's good company.|I like that neighbor.|That fish is nice.|Nice to have them nearby.|I like being near that fish.|Company makes this spot nicer.|A nice neighbor.|Good company, that fish.|What is that neighbor noticing?|I like that neighbor's company.",
        "A little space, neighbor.|I need space from that fish.|Some room, neighbor.|I prefer a little distance.|A bit more room, please.|Some space would be nice.|Room for both of us?|A little room between us.|Prefer a little space.|Some distance suits me.|Could we have more room?|A quieter corner, perhaps?",
        "Some company would be nice.|Feeling sociable.|Ready for some company.|Who's around?|A little company, maybe.|Could I join someone?|Room for another swimmer?|Company sounds lovely.|A little company is fine.|Might enjoy a neighbor.|Who could be nearby?|Anyone interesting around?",
        "A little space suits me.|Happy doing my own thing.|Happy on my own.|My own space feels good.|A quiet moment is nice.|Content right here.|A little me-time feels nice.|Happy with a quiet moment.|Quite content here.|My own little moment.|What can I notice quietly?|A moment to look around.",
        "You've been kind to me.|Thanks for caring for me.|You've treated me well.|Your kindness stands out.|You've been kind to me.|Thank you for being kind.|You've been good to me.|Your care means a lot.|You've been kind. Thanks.|I appreciate your care.|Kindness stays with me.|That care felt good.",
        "That scared me before.|I felt startled before.|That fright stayed with me.|I've felt startled before.|That was scary before.|Please, gently this time.|You startled me before.|Gentler this time, please.|That startled me before.|A little cautious now.|Will it be gentler now?|That surprise felt scary.",
        "A quiet little moment.|Just looking around.|Plenty to look at.|A good quiet moment.|It's quiet here.|Just a little pause.|Nice sharing this quiet.|A quiet moment with you.|Quite happy here.|Just being me.|What will I notice next?|Always something to notice."
    };
    static readonly IReadOnlyList<FishDialogueLine>[][] Cache = Build();
    static IReadOnlyList<FishDialogueLine>[][] Build()
    {
        var result = new IReadOnlyList<FishDialogueLine>[19][];
        for (int i = 1; i < result.Length; i++)
        {
            string[] row = Rows[i - 1].Split('|');
            if (row.Length != 12) throw new InvalidOperationException("Dialogue tone coverage");
            result[i] = new IReadOnlyList<FishDialogueLine>[6];
            for (int t = 0; t < 6; t++) result[i][t] = Array.AsReadOnly(new[] {
                new FishDialogueLine(((FishDialogueIntentType)i) + "." + ((FishDialogueTone)t) + ".0", row[t*2], (FishDialogueTone)t),
                new FishDialogueLine(((FishDialogueIntentType)i) + "." + ((FishDialogueTone)t) + ".1", row[t*2+1], (FishDialogueTone)t) });
        }
        return result;
    }
    public static IReadOnlyList<FishDialogueLine> Lines(FishDialogueIntentType intent, FishDialogueTone tone) =>
        (int)intent > 0 && (int)intent < Cache.Length && (int)tone >= 0 && (int)tone < 6 ? Cache[(int)intent][(int)tone] : Array.Empty<FishDialogueLine>();
}
