using NGJ.Combat;
using UnityEngine;
using UnityEngine.UI;
namespace SlugWhitebox
{
    // 数据直接读取统一战斗组件；HUD 不维护自己的资源和技能计时。
    public sealed class SlugHud : MonoBehaviour
    {
        static readonly Color Ink=ClientFlow.ClientUI.Ink, Gold=ClientFlow.ClientUI.Gold, Cream=ClientFlow.ClientUI.Cream, Muted=ClientFlow.ClientUI.Muted;
        static readonly Color Red = new Color(1,.32f,.21f), Track = new Color(.12f,.075f,.05f,.8f);
        static readonly Vector2 Center = new Vector2(.5f,.5f);
        public SlugGame game;
        public Text counter;
        GameObject canvas;
        Font font;
        Text crosshair, notice, evolutionLabel, health, noise, weapon, tutorial;
        RawImage weaponIcon;
        Text swapHint, glandCount;
        Image experienceFill, healthFill, noiseFill;
        RectTransform threshold;
        SniperScope scope;
        Text[] choices = new Text[3];
        bool showedReadyHint;
        float readyHintUntil;
        struct ActionRow
        {
            public Image keycap;
            public Text key, name, status;
        }
        ActionRow primary, secondary;

        public void ResetTutorial()
        {
            showedReadyHint = false;
            readyHintUntil = 0;
        }

        ActionRow Row(Transform parent, string title, float y)
        {
            var root = Node(parent,title,Center,new Vector2(0,y),new Vector2(278,28));
            var cap = Box(root,"按键",new Vector2(-112,0),new Vector2(50,25),Track);
            var key = Label(cap.transform,"键名",Center,Vector2.zero,new Vector2(50,24),15,Cream);
            key.GetComponent<Outline>().enabled = false;
            return new ActionRow {
                keycap = cap, key = key,
                name = Label(root,"名称",Center,new Vector2(-25,0),new Vector2(104,26),18,Cream,TextAnchor.MiddleLeft),
                status = Label(root,"消耗",Center,new Vector2(84,0),new Vector2(110,26),16,Cream,TextAnchor.MiddleRight)
            };
        }

        Image Bar(Transform parent,string title,float y,float width,float height,Color color)
        {
            var track = Box(parent,title,new Vector2(0,y),new Vector2(width+4,height+4),Ink);
            Box(track.transform,"槽",Vector2.zero,new Vector2(width,height),new Color(.28f,.21f,.16f));
            var fill = Box(track.transform,"进度",new Vector2(-width/2,0),new Vector2(width,height),color);
            fill.rectTransform.pivot = new Vector2(0,.5f);
            return fill;
        }
        public void Build()
        {
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},24);
            canvas=new GameObject("战斗HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));canvas.transform.SetParent(transform,false);
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var scopeRect=Node(canvas.transform,"狙击瞄准镜",new Vector2(.5f,.5f),Vector2.zero,Vector2.zero);
            scopeRect.anchorMin=Vector2.zero;scopeRect.anchorMax=Vector2.one;scopeRect.offsetMin=scopeRect.offsetMax=Vector2.zero;
            scope=scopeRect.gameObject.AddComponent<SniperScope>();scope.raycastTarget=false;scope.gameObject.SetActive(false);
            var map = Node(canvas.transform,"小地图",new Vector2(0,1),new Vector2(86,-86),new Vector2(136,136));
            map.gameObject.AddComponent<UIMinimap>().Bind(game.player,game.view);
            var info = Node(canvas.transform,"关卡",new Vector2(0,1),new Vector2(256,-50),new Vector2(174,68));
            counter = Label(info,"敌情",Center,new Vector2(0,18),new Vector2(174,26),18,Cream,TextAnchor.MiddleLeft);
            evolutionLabel = Label(info,"成长",Center,new Vector2(0,-9),new Vector2(174,24),15,Cream,TextAnchor.MiddleLeft);
            experienceFill = Bar(info,"生物质",-26,170,3,Gold);
            notice = Label(canvas.transform,"提示",new Vector2(1,1),new Vector2(-222,-45),new Vector2(400,62),18,Cream,TextAnchor.MiddleRight);
            crosshair = Label(canvas.transform,"准星",Center,Vector2.zero,new Vector2(60,54),24,Cream);
            var vitals = Node(canvas.transform,"生命与噪值",Vector2.zero,new Vector2(144,67),new Vector2(236,94));
            health = Label(vitals,"生命",Center,new Vector2(0,30),new Vector2(236,32),22,Cream,TextAnchor.MiddleLeft);
            healthFill = Bar(vitals,"生命条",7,232,12,Red);
            noise = Label(vitals,"噪值",Center,new Vector2(0,-17),new Vector2(236,24),17,Gold,TextAnchor.MiddleLeft);
            noiseFill = Bar(vitals,"噪值条",-36,232,7,Gold);
            threshold = Box(noiseFill.transform.parent,"技能消耗线",Vector2.zero,new Vector2(3,13),Cream).rectTransform;

            var equipment = Node(canvas.transform,"切换武器",new Vector2(1,0),new Vector2(-74,73),new Vector2(104,104));
            var circle = equipment.gameObject.AddComponent<HudShape>();
            circle.sides = 64;
            circle.border = 3;
            circle.color = new Color(.88f,.66f,.34f);
            circle.raycastTarget = false;
            weaponIcon = Node(equipment,"模型缩略图",Center,Vector2.zero,new Vector2(98,98)).gameObject.AddComponent<RawImage>();
            weaponIcon.raycastTarget = false;
            weapon = Label(equipment,"武器名称",Center,new Vector2(-124,15),new Vector2(120,30),21,Cream,TextAnchor.MiddleRight);
            swapHint = Label(equipment,"操作",Center,new Vector2(-124,-18),new Vector2(120,42),16,Cream,TextAnchor.MiddleRight);

            var actions = Node(canvas.transform,"释放技能",new Vector2(1,0),new Vector2(-423,79),new Vector2(278,118));
            glandCount = Label(actions,"声腺存量",Center,new Vector2(82,46),new Vector2(114,24),16,Cream,TextAnchor.MiddleRight);
            primary = Row(actions,"武器技能",15);
            secondary = Row(actions,"声腺技能",-17);
            for (int i=0;i<choices.Length;i++)
                choices[i] = Label(actions,"选择声腺技能",Center,new Vector2(-21+i*66,-47),new Vector2(65,24),15,Cream);
            Label(actions,"切换提示",Center,new Vector2(-107,-47),new Vector2(64,24),15,Cream).text = "切换";
            tutorial = Label(actions,"首次蓄满",Center,new Vector2(-54,46),new Vector2(170,26),16,Gold,TextAnchor.MiddleLeft);
            Refresh();
        }
        static RectTransform Node(Transform parent,string name,Vector2 anchor,Vector2 pos,Vector2 size)
        {
            var rt=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;rt.SetParent(parent,false);rt.anchorMin=rt.anchorMax=anchor;rt.pivot=new Vector2(.5f,.5f);rt.anchoredPosition=pos;rt.sizeDelta=size;return rt;
        }
        static Image Box(Transform parent,string name,Vector2 pos,Vector2 size,Color tint)
        {
            var rt=Node(parent,name,new Vector2(.5f,.5f),pos,size);var image=rt.gameObject.AddComponent<Image>();image.color=tint;image.raycastTarget=false;return image;
        }
        Text Label(Transform parent,string name,Vector2 anchor,Vector2 pos,Vector2 size,int fontSize,Color tint,TextAnchor align=TextAnchor.MiddleCenter)
        {
            var rt=Node(parent,name,anchor,pos,size);var label=rt.gameObject.AddComponent<Text>();label.font=font;label.fontSize=fontSize;label.color=tint;label.alignment=align;label.raycastTarget=false;label.horizontalOverflow=HorizontalWrapMode.Wrap;label.verticalOverflow=VerticalWrapMode.Overflow;
            var outline=rt.gameObject.AddComponent<Outline>();outline.effectColor=Ink;outline.effectDistance=new Vector2(1,-1);return label;
        }
        bool ShowAction(ActionRow row, string binding, SkillDefinition ability)
        {
            row.keycap.transform.parent.gameObject.SetActive(ability);
            if (!ability) return false;
            bool ready = game.runner.CanCast(ability);
            row.keycap.color = ready ? Gold : Track;
            row.key.color = ready ? Ink : Cream;
            row.key.text = binding;
            string title = ability.displayName;
            row.name.text = title.Substring(title.LastIndexOf('·')+1);
            float wait = game.runner.CooldownRemaining(ability);
            row.status.color = ready ? Gold : Cream;
            row.status.text = wait > 0 ? $"冷却 {Mathf.CeilToInt(wait)} 秒" :
                ability.resource == ResourceType.Noise ? $"耗 {ability.cost:0.#} 噪值" :
                $"耗 {ability.cost:0.#} 声腺";
            return ready;
        }

        public void Refresh()
        {
            if (!counter || !game || !game.stats) return;
            var g = game;
            canvas.SetActive(g.Running);
            if (!g.Running) return;
            var stats = g.stats;
            shownWeapon = g.weapon;
            shownSkill = g.skill;
            nextStatusRefresh = Time.unscaledTime + .1f;
            RefreshAim();
            counter.text = g.sector < 0 ? "" : $"区域 {g.sector+1:00}    剩余 {g.Remaining} 敌人";
            var growth = g.progression ? g.progression.State : null;
            evolutionLabel.text = growth != null ? $"Lv.{growth.Level}    进化点 {growth.Points}" : "";
            experienceFill.rectTransform.sizeDelta = new Vector2(growth != null ? 170*Mathf.Clamp01((float)growth.Experience/growth.NextLevelCost) : 0,3);
            notice.text = stats.IsAbsorbing ? $"共鸣吸收中  {stats.AbsorbedNoise:0}" :
                Time.time < g.noticeUntil ? g.notice : g.levelFlow ? g.levelFlow.ProgressText : "";

            float hp = Mathf.Clamp01(stats.Health/stats.maxHealth);
            health.text = $"生命  {Mathf.CeilToInt(stats.Health)} / {stats.maxHealth:0}";
            health.color = hp <= .3f || Time.time < g.damageUntil ? Red : Cream;
            healthFill.rectTransform.sizeDelta = new Vector2(232*hp,12);
            noise.text = $"噪值  {Mathf.FloorToInt(stats.Noise)} / {stats.maxNoise:0}";
            noiseFill.rectTransform.sizeDelta = new Vector2(232*Mathf.Clamp01(stats.Noise/stats.maxNoise),7);

            var gun = g.weapons ? g.weapons.equipped : null;
            var ability = gun ? gun.skill : null;
            glandCount.text = $"声腺 {Mathf.FloorToInt(stats.Glands)} / {stats.maxGlands:0}";
            weapon.text = gun ? gun.displayName : "";
            swapHint.text = g.IsSniperEquipped ? "右键瞄准\n滚轮切枪" : "滚轮切枪";
            var icons = g.weaponIcons;
            weaponIcon.texture = icons != null && g.weapon >= 0 && g.weapon < icons.Length ? icons[g.weapon] : null;
            weaponIcon.enabled = weaponIcon.texture != null;
            threshold.gameObject.SetActive(ability && ability.resource == ResourceType.Noise && ability.cost <= stats.maxNoise);
            if (ability) threshold.anchoredPosition = new Vector2(232*ability.cost/stats.maxNoise-116,0);
            string key = g.IsSniperEquipped ? "E" : "右键";
            bool ready = ShowAction(primary,key,ability);
            if (ready && !g.UsedWeaponSkill && !showedReadyHint)
            {
                showedReadyHint = true;
                readyHintUntil = Time.time + 5;
            }
            tutorial.text = ready && !g.UsedWeaponSkill && Time.time < readyHintUntil ? $"按{key}释放武器技能" : "";
            ShowAction(secondary,"Q释放",g.glandSkills[g.skill]);
            for (int i=0;i<choices.Length;i++)
            {
                var skill = i < g.glandSkills.Length ? g.glandSkills[i] : null;
                choices[i].text = skill ? "ZXC"[i] + " " + skill.displayName : "";
                choices[i].color = i == g.skill ? Gold : Cream;
            }
        }
        float nextStatusRefresh;
        int shownWeapon = -1, shownSkill = -1;

        void LateUpdate()
        {
            if (!crosshair || !game) return;
            if (!game.Running) { if (canvas.activeSelf) canvas.SetActive(false); return; }
            if (!canvas.activeSelf) { Refresh(); return; }
            RefreshAim();
            if (Time.unscaledTime < nextStatusRefresh && shownWeapon == game.weapon && shownSkill == game.skill) return;
            Refresh();
        }

        void RefreshAim()
        {
            var g = game;
            bool hit = g.Running && Time.time < g.hitUntil;
            crosshair.text = g.Running ? (hit ? "×" : "+") : "";
            crosshair.fontSize = hit ? 32 : 24;
            crosshair.color = hit ? (g.HitMarker == 3 ? new Color(1f,.38f,.23f) : g.HitMarker == 2 ? Gold : Cream) :
                Time.time < g.damageUntil ? Red : Cream;
            scope.gameObject.SetActive(g.IsSniperAiming);
            crosshair.gameObject.SetActive(!g.IsSniperAiming || hit);
        }
        public void GlandFlash(bool gain){Refresh();}
        void OnDestroy(){if(font)Destroy(font);}
    }
}
