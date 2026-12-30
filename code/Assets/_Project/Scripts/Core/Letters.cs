using System.Collections.Generic;

namespace Vargsund.Core
{
    /// <summary>残された紙1枚。何が起きたかは、書いた人が見たことだけで伝える。
    /// 書き方の決まり: 誰かに宛てた紙は、言葉を削らず、つながりのある文で、読む相手に話しかける。その人らしい口調と気持ちを出す。短い文を並べたメモ調や、決めぜりふで終える形にしない。
    /// 自分用の日誌や手帳は、用件だけの普通のメモでよい（予定・買う物・天気・愚痴）。読み手へ呼びかけない。</summary>
    public sealed class Letter
    {
        public readonly string Id; readonly (string ja, string en) title, body;
        public Letter(string id, (string, string) title, (string, string) body) { Id = id; this.title = title; this.body = body; }
        public string Title => Words.Current == Language.Japanese ? title.ja : title.en;
        public string Body => Words.Current == Language.Japanese ? body.ja : body.en;
    }

    public static class Letters
    {
        /// <summary>場所の名前で決まる。同じ場所の2枚目からは順に別の紙になる。無ければ null。</summary>
        public static Letter At(string site, int number = 0) => all.Find(l => l.Id == (number == 0 ? site : site + (number + 1)));
        public static Letter Find(string id) => all.Find(l => l.Id == id);
        public static IReadOnlyList<Letter> All => all;

        static readonly List<Letter> all = new List<Letter>
        {
            new Letter("beach", ("乗船名簿", "Passenger list"),
                ("3号船の名簿を任されました。\n定員は40人なのですが、今は67人乗っています。子どもたちが船の中を走り回るので、もしかしたら二回数えてしまった子がいるかもしれません。\n\n熱のある方には、船尾のほうへ移ってもらっています。ハンスさんには「病人扱いするな」とずいぶん怒られましたが、ほかの人にうつすわけにもいかないので、わかってもらうしかありません。\n水は一人一日半リットルです。コップが足りなくて、みんなで回して飲んでいるのが少し心配です。\n\n名前に線を引いてあるのは、亡くなって海に帰した方です。夜のうちに亡くなった方の中には、名前を聞けなかった人もいます。\nもし家族を探してこの名簿を見ている方がいたら、本当にごめんなさい。",
                 "I've been put in charge of the list for boat 3.\nIt's meant to carry 40, but we have 67 people on board. The children keep running up and down, so I may well have counted one or two of them twice.\n\nI've asked everyone with a fever to move to the stern. Hans was furious with me and said he wouldn't be treated like an invalid, but we can't let it spread to the others, so he'll just have to put up with it.\nEveryone gets half a litre of water a day. We don't have enough cups and people are passing them round, which worries me a little.\n\nA line through a name means that person died and we gave them to the sea. Some of the people who died in the night never got to tell us their names.\nIf you're reading this because you are looking for your family, I am so sorry.")),
            new Letter("village", ("台所の書き置き", "Note on a kitchen table"),
                ("イーダ\n\n鍵はいつものところにおいてあるわ。\n\n川の水は絶対に飲まないで！トーネのところは沸かして飲んだのに全員お腹を壊したの。\n井戸の水は昨日も飲んだけど、今の所なんともないからまだ大丈夫だと思うわ。\n\n父さんのことは帰ったらちゃんと話す。\n夜になると裏の戸を叩いてくるの。何度も名前を呼びながらやめてって言ってるんだけど、もう私の声は届かないみたい。\n\n缶詰は上の棚の奥にしまってあるわ。ただ、あなたの嫌いな豆の缶詰しかもう残ってないの。ごめんなさいね。私はこれからヒルデの家族の様子を見に行ってくるわ。\nその間お留守番をお願いね。\n\n母",
                 "Ida,\n\nI've left the key in the usual place.\n\nWhatever you do, don't drink the river water! Tone's family boiled theirs first and every one of them was still sick.\nI had some from the well yesterday and I feel fine so far, so I think that's still safe.\n\nI'll tell you about your father properly when I get home.\nAt night he comes and bangs on the back door. I keep calling his name and begging him to stop, but I don't think he can hear me any more.\n\nThe tins are at the back of the top shelf. I'm afraid the only ones left are the beans you can't stand. I'm sorry, love. I'm going over to see how Hilde and her family are getting on.\nLook after the house for me while I'm out.\n\nMum")),
            new Letter("village2", ("漁協の貼り紙", "Harbour notice"),
                ("組合員のみなさまへ\n\n本日より当分の間、漁に出るのを控えていただきますようお願いいたします。\nすでに獲った魚は食べずに、浜の焼き場までお持ちください。もったいないからといって、犬や猫に与えるのもおやめください。\n手足がしびれる方や、けがをしても痛みを感じない方は、早めに診療所で診てもらってください。\n\n燃料代の払い戻しは、来週から事務所で受け付ける予定です。\n漁業協同組合\n\n（下に鉛筆で）\nうちのオーラは月曜日に診療所へ行ったきり、まだ帰ってきません。どこかで見かけた人がいたら、赤い屋根の家まで教えに来てください。夜中でもかまいません。お願いします。",
                 "To all members,\n\nWe must ask you not to go out fishing for the time being, starting today.\nPlease don't eat any fish you have already caught. Bring it down to the fire on the beach instead, and please don't give it to your dogs or cats just because it seems a waste.\nIf your hands or feet are going numb, or if you've hurt yourself and can't feel any pain, please go and be seen at the clinic as soon as you can.\n\nWe expect to start refunding fuel at the office from next week.\nThe Fishermen's Association\n\n(in pencil, below)\nMy Ola went to the clinic on Monday and he still hasn't come home. If anybody has seen him, please come and tell me at the house with the red roof. I don't mind if it's the middle of the night. Please.")),
            new Letter("sawmill", ("作業日誌", "Work log"),
                ("月曜　くもり\nラーシュが鋸で指を2本やった。手当てはしたけど、本人は痛くないと言って普通に昼飯を食べていた。さすがに変だと思う。\n\n火曜　雨\nラーシュ休み。\n鋸のベルトが切れたので交換。予備はこれで最後。来週注文すること。\n\n水曜　雨\n4人来ない。電話しても誰も出ないので、昼で機械を止めた。\n給料日の前に全員に連絡をとらないと。\n\n木曜　晴れ\nペールと二人だけ。\n鋸を回していたら、音につられて林から3人出てきた。うちの連中じゃない。事務所に逃げ込んで、暗くなるまで出られなかった。\nもう鋸は回さない。発電機もやめておく。",
                 "Mon, cloudy\nLars took two fingers off on the saw. Got him bandaged up, but he said it didn't hurt and just ate his lunch as usual. That can't be right.\n\nTue, rain\nLars off sick.\nBelt on the saw went, so I changed it. That was the last spare. Order more next week.\n\nWed, rain\nFour men didn't come in. Nobody answers when I ring, so I shut the machines down at noon.\nNeed to get hold of everyone before payday.\n\nThu, clear\nOnly Per and me.\nWe were running the saw and the noise brought three people out of the trees. Not our lot. Ran for the office and couldn't get out till dark.\nNo more running the saw. I'll leave the generator off as well.")),
            new Letter("clinic", ("看護師の申し送り", "Nurse's handover note"),
                ("マリット先生へ\n\n何度かお電話したのですがつながらないので、ここに書いておきます。\n\n抗菌薬は、傷口が膿んでしまった方と、お腹を壊した方にはよく効いています。ただ、例の患者さんには3人に使ってみて、3人とも良くなりませんでした。残りも少ないので、もう使わないほうがいいと思います。\n\n脈はちゃんとあるんです。でも、眠っているところを誰も見ていませんし、腕をつねっても痛がりません。\nこちらの姿が見えなくなると、しばらく探し回ってから、あきらめるみたいです。昨日はカーテンを閉めたら静かになってくれました。\n\n今残っているのは、抗菌薬が6つと包帯が9つです。\nもう二日も寝ていないので、奥の部屋で少しだけ休ませてもらいます。戻られたら遠慮なく起こしてくださいね。\n\nソルヴェイ",
                 "Dear Dr Marit,\n\nI've tried to ring you several times and can't get through, so I'm leaving this here for you.\n\nThe antibiotics are working well for infected wounds and for the people with bad stomachs. But I've tried them on three of the other patients and none of the three got any better. We don't have many left, so I don't think we should use any more on them.\n\nThey do have a pulse. It's just that nobody has ever seen one of them asleep, and they don't mind at all if you pinch their arm.\nWhen they can't see us any more they look around for a while and then seem to give up. Yesterday I drew the curtains and they went quiet for me.\n\nWe have six antibiotics and nine bandages left.\nI haven't slept for two days, so I'm going to lie down in the back room for a little while. Please do wake me when you get in.\n\nSolveig")),
            new Letter("cabin", ("見張りの記録", "Lookout's log"),
                ("11日目\n夜、村に明かりが3つ。昨日と同じ家だと思う。\n\n12日目\n明かりは2つ。右端の家が消えた。\n\n15日目\n足をひねって二日寝ていた。明かりは1つだけになっている。港の近くの家。\n\n19日目\n明かりなし。明日もう一度見て、だめなら下りることも考える。\n\n20日目\n沖から見えるかと思って昼に火を焚いたら、下から感染したのが4人も登ってきた。朝まで屋根の上。寒くて死ぬかと思った。\n湿った薪は煙が出すぎる。次は乾いたのを使って、小さく焚くこと。",
                 "Day 11\nThree lights in the village tonight. Same houses as yesterday, I think.\n\nDay 12\nTwo lights. The house on the far right has gone dark.\n\nDay 15\nTwisted my ankle and spent two days in bed. Only one light now. The house near the harbour.\n\nDay 19\nNo lights. I'll look again tomorrow, and if there's still nothing I might have to go down.\n\nDay 20\nLit a fire at midday in case a ship could see it, and four infected came up from below instead. Spent the night on the roof. Thought I'd freeze to death.\nDamp wood makes far too much smoke. Use dry wood next time and keep it small.")),
            new Letter("tarn", ("釣り人の手帳", "Angler's notebook"),
                ("・朝5時から7時ごろがいちばん釣れる。夕方もまあまあ\n・風が強い日は一匹も釣れなかった\n・エサはミミズでいい。石の下にたくさんいる\n\n池の水をそのまま飲んで、三日間腹を壊した。見た目はきれいなのに。必ず沸かすこと。\n\n今日で二週間。毎日焼き魚なのでさすがに飽きた。塩を持ってくればよかった。\n\n昨日のは40センチはあったと思う。糸が切れて逃げられた。明日は太いほうの糸を使ってみる。",
                 "- Best between 5 and 7 in the morning. Evenings aren't bad either\n- Caught nothing at all on windy days\n- Worms are fine for bait. Plenty of them under the stones\n\nDrank straight from the tarn and had a bad stomach for three days. It looked so clean, too. Always boil it.\n\nTwo weeks today. Grilled fish every day and I'm sick of it. Should have brought salt.\n\nThe one yesterday must have been 40 cm. The line snapped and he got away. I'll try the thicker line tomorrow.")),
            new Letter("lighthouse", ("灯台守の日誌", "Keeper's log"),
                ("4日　西の風、強し\nレンズが潮で真っ白だったので磨いた。階段の途中で二回休んだ。歳だな。\n\n5日　西の風\n21時すぎ、沖に船。灯りで合図を送ったら返事が来た。本を引きながら読んだら「近づくな」だった。読み間違いかと思って聞き直したが、同じ返事だった。\n\n6日　くもり\n船はまだいる。こちらからはもう合図しなかった。\n\n7日　晴れ\n船はいなくなった。\n油の残りが少ない。それに灯りをつけると、下の道から感染者が集まってくる。今夜から消しておくことにする。\n灯りを消すのは、ここに来てから初めてだ。",
                 "4th. Wind W, strong\nLens was white with salt, so I polished it. Had to stop for a rest twice on the stairs. I'm getting old.\n\n5th. Wind W\nShip offshore a little after 21:00. Signalled with the lamp and got an answer. Looked it up in the book and it said \"keep away\". Thought I'd misread it and asked again, but the answer was the same.\n\n6th. Cloudy\nShip still there. I didn't signal again.\n\n7th. Clear\nShip gone.\nNot much oil left, and the light brings the infected up from the road. I'll keep it off from tonight.\nFirst time I've put it out since I came here.")),
            new Letter("camp", ("検疫隊 指示書", "Quarantine unit orders"),
                ("第4班 各員\n\n1．水源の封鎖作業は、本日をもって中止とする。\n2．日没までに北の検問所へ移動すること。車両は残していくこと。\n3．自力で歩けない者は、搬送の対象としない。\n4．弾薬は数を確認したうえで、検問所で返納すること。\n\n（裏に）\nベルグへ\n3番のことだけど、俺は聞かなかったことにする。ヨナスは俺とお前で交代で背負っていこう。あいつの母さんに、必ず連れて帰るって約束したんだ。\n隊長には、俺たちは先に出たと言ってある。暗くなる前に、裏の柵のところで待っていてくれ。",
                 "To all members of Squad 4\n\n1. Work to seal the water source is cancelled as of today.\n2. The squad will move to the north checkpoint before sunset. Vehicles are to be left behind.\n3. Anyone unable to walk unaided will not be transported.\n4. Ammunition is to be counted and handed in at the checkpoint.\n\n(on the back)\nBerg,\nAbout number 3, I'm going to pretend I never heard it. You and I can take turns carrying Jonas. I promised his mum I'd bring him home, whatever happens.\nI've told the captain that we've already set off. Wait for me by the fence at the back before it gets dark.")),
            new Letter("checkpoint", ("検問所の伝言板", "Checkpoint message board"),
                ("ここまで来てくださった方へ\n申し訳ありませんが、この先の道はもう通れません。感染をこれ以上広げないために、昨日、道を爆破しました。ここで待っていても迎えは来ませんので、海のほうへ引き返してください。本当にすみません。\n\n・\n\n弟のエリクを探しています。19歳で、緑色の上着を着ています。もし見かけたら、漁村のリンドまで知らせてください。どんな小さなことでもかまいません。\n\n・\n\n裏のタンクにまだ水が残っていました。のどが渇いている人は、よかったら使ってください。\n\n・\n\nタンクの水は飲まないでください！さっき飲んだ人が3人とも吐いてしまいました。親切で書いてくれたんだと思うけど、本当に危ないです。",
                 "To anyone who has made it this far,\nI'm sorry, but you can't get any further along this road. We blew it up yesterday to stop the infection from spreading. Nobody will be coming to collect you here, so please turn round and go back towards the sea. I really am sorry.\n\n・\n\nI'm looking for my brother Erik. He's 19 and he's wearing a green jacket. If you've seen him, please let me know. My name is Lind and I'm in the fishing village. Anything at all would help.\n\n・\n\nThere was still some water left in the tank round the back. If you're thirsty, please help yourself.\n\n・\n\nPlease DON'T drink the water in the tank! Three people had some just now and all three of them were sick. I'm sure whoever wrote that meant well, but it really isn't safe.")),
        };
    }

    /// <summary>閉じた扉の持ちこたえ。叩かれるほど減り、放っておいても直らない。</summary>
    public sealed class DoorHold
    {
        public float Left = 100;
        public bool Broken => Left <= 0;
        /// <summary>1回叩く。1体なら約25秒、3体なら約9秒で破れる。破れた時だけ true。</summary>
        public bool Blow(double roll) { if (Broken) return false; Left -= 4.5f + 3 * (float)roll; return Broken; }
    }

    /// <summary>眠り。目を覚ます理由と、時間の早回し。</summary>
    public static class Sleep
    {
        public const float Seconds = 24, Hours = 8;           // 画面の上での長さ（秒）と、過ぎる時間
        /// <summary>眠れない理由（tell.*）。眠れるなら null。</summary>
        public static string Refuses(Survivor b, bool hunted) => hunted ? "tell.rest_hunted" : b.OpenWounds > 0 ? "tell.rest_bleeding" : b.Temperature < 35.2f ? "tell.rest_cold" : b.Food < 6 || b.Water < 6 ? "tell.rest_hungry" : null;
        /// <summary>1時間ごとに、物音で起こされる見込み。屋内で扉を閉めるほど低い。</summary>
        public static double Disturbed(bool roof, bool shut, bool night) => (roof ? shut ? 0.015 : 0.06 : 0.1) * (night ? 1.4 : 1);
    }
}
