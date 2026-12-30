// OverlayView.cs — the game-over dialog, the rules dialog and the choice box of a Show off
// with Choose one, all drawn over a dimmed screen. The choice box has one button for each
// thing to pick and one to cancel: the buttons are copies of the dialog's own button, made
// when the box is first shown, so the scene needs nothing new for it.
// The hierarchy is the Overlay object of the Game scene. It is saved inactive so
// it does not cover the rest of the UI in the editor; enable it there to edit the dialog
// (GameController hides it again when a game starts).
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UTCG.Core;

namespace UTCG.Presentation
{
    public sealed class OverlayView : MonoBehaviour
    {
        public RectTransform Dialog;
        public TextMeshProUGUI TitleText;
        public TextMeshProUGUI BodyText;
        public ScrollRect BodyScroll;
        public Button ActionButton;
        public TextMeshProUGUI ActionLabel;

        [Header("Dialog size per use")]
        public Vector2 GameOverSize = new Vector2(760, 300);
        public Vector2 RulesSize = new Vector2(1240, 796);   // the text area ends where a line does
        [Tooltip("The box that asks which effect of a Show off to take (Choose one): room for three buttons side by side")]
        public Vector2 ChoiceSize = new Vector2(760, 236);

        private System.Action _onButton;
        private bool _init;
        // the buttons of the things to pick, left of the dialog's own button (which cancels); copies of that button
        private readonly System.Collections.Generic.List<Button> _choices = new System.Collections.Generic.List<Button>();
        private System.Action<int> _onChoice;

        /// <summary>The buttons of the choice box that are on show, in the order of the things to pick; empty while no choice is asked.</summary>
        public System.Collections.Generic.List<Button> ChoiceButtons
        {
            get
            {
                var shown = new System.Collections.Generic.List<Button>();
                foreach (var b in _choices) if (b != null && b.gameObject.activeSelf) shown.Add(b);
                return shown;
            }
        }

        private void Awake() => Init();

        private void Init()
        {
            if (_init) return;
            _init = true;
            ActionButton.onClick.AddListener(() => _onButton?.Invoke());
        }

        public bool IsVisible => gameObject.activeSelf;

        private void Show(string title, string body, string buttonLabel, System.Action onButton, Vector2 size, TextAlignmentOptions bodyAlign)
        {
            Init();
            foreach (var b in _choices) if (b != null) b.gameObject.SetActive(false);   // only the choice box has them
            TitleText.text = title;
            BodyText.text = UiTheme.Emphasise(body);
            BodyText.alignment = bodyAlign;
            ActionLabel.text = buttonLabel;
            _onButton = onButton;
            Dialog.sizeDelta = size;
            gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            BodyScroll.verticalNormalizedPosition = 1f;
        }

        public void ShowGameOver(bool won, int turnNumber, System.Action onPlayAgain)
        {
            string body = (won ? "Soul ของบอทแตกสลายแล้ว คุณชนะในเทิร์นที่ " : "Soul ของคุณแตกสลาย บอทชนะในเทิร์นที่ ") + turnNumber;
            Show(won ? "YOU WIN!" : "GAME OVER", body, "เล่นอีกครั้ง", onPlayAgain, GameOverSize, TextAlignmentOptions.Center);
        }

        public void ShowRules(System.Action onClose)
        {
            Show("กติกาที่ใช้ในต้นแบบนี้", RulesText, "ปิด", onClose, RulesSize, TextAlignmentOptions.TopLeft);
        }

        /// <summary>
        /// Asks the player to pick one of a few things: a button for each, and the dialog's own
        /// button to cancel. Nothing is picked until a button is pressed.
        /// </summary>
        /// <param name="options">the label of each thing to pick (at most three fit beside the cancel button)</param>
        /// <param name="onPick">the index of the one that was picked</param>
        public void ShowChoice(string title, string body, System.Collections.Generic.IList<string> options, System.Action<int> onPick, System.Action onCancel)
        {
            Show(title, body, "ยกเลิก", onCancel, ChoiceSize, TextAlignmentOptions.Center);
            _onChoice = onPick;
            var row = ActionButton.transform.parent;
            for (int i = 0; i < options.Count; i++)
            {
                if (i >= _choices.Count)
                {
                    int index = i;
                    var copy = Instantiate(ActionButton, row);
                    copy.name = "ChoiceButton" + i;
                    copy.onClick.RemoveAllListeners();   // none of the scene's; the dialog's own were added in code and are not copied
                    copy.onClick.AddListener(() => _onChoice?.Invoke(index));
                    _choices.Add(copy);
                }
                var button = _choices[i];
                button.transform.SetSiblingIndex(i);   // in order, left of the cancel button
                var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
                if (label != null) label.text = options[i];
                button.gameObject.SetActive(true);
            }
            ActionButton.transform.SetAsLastSibling();
            Canvas.ForceUpdateCanvases();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        // the section about the five Souls, written from the table the engine plays by (SoulDefinition)
        private static string SoulRules()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>Soul 5 สี</b>\n");
            sb.Append("• สีของ Soul เลือกตอนสร้างเด็คในหน้าจัดเด็ค · Soul ของเด็คเริ่มต้นและของบอทเลือกได้ในหน้านั้นเช่นกัน (บอท: สุ่มสีทุกเกมถ้าไม่เลือก)\n");
            foreach (var d in SoulDefinition.All)
                sb.Append("• " + UiTheme.Tag(UiTheme.OfSoul(d.Color)) + "สี" + d.ColorName + "</color> (" + d.CostText + "): " + SoulText.Detail(d.Color) + "\n");
            sb.Append("• ป้ายบนยูนิต: " + SoulText.RootedTag + " = ถูกห้ามเคลื่อนที่ · " + SoulText.ShieldTag + "2 = กันดาเมจได้อีก 2 · " + SoulText.AnchoredTag +
                " = ยึดตำแหน่ง · ทั้งหมดหมดเมื่อจบเทิร์นของอีกฝ่าย\n");
            sb.Append("• ปุ่มสกิลสีเทา = ใช้ไม่ได้ตอนนี้ ชี้ค้างที่ปุ่มเพื่อดูเหตุผล · การ์ดที่ระบุ Tribe ใช้ได้เฉพาะกับ Soul สีนั้น\n\n");
            return sb.ToString();
        }

        public static readonly string RulesText =
            "<b>การเตรียม</b>\n" +
            "• เด็คเริ่มต้น (เด็คทดสอบเซ็ต 1): เด็คหลัก 30 ใบ (มอนสเตอร์เซ็ต 1 ทั้ง 11 ชนิด อย่างละ 2 ใบ, Annoying Dog 2, Just Acting 6) · Field deck คนละ 3 ใบ รวมกันแล้วสับ · Boss คนละ 1 ใบ (คว่ำ) · <b>ไม่มีไอเทมในเด็ค</b>: ไอเทมซื้อจากร้านค้า\n" +
            "• เปิด Field ใบบนสุดหงายไว้ข้าง Field deck (ร้านค้าแรกมาพร้อม Field ใบนี้) · จั่ว 5 ใบ · ทุกคนเริ่มด้วยกระเป๋าว่างและ 0 G · สุ่มผู้เล่นคนแรก\n" +
            "• Soul 20 HP อยู่กลางฝั่งของตัวเอง (5x3) · HP ถึง 0 แพ้ทันที\n\n" +
            "<b>ลำดับเทิร์น</b>\n" +
            "• ผู้เล่นคนแรก เทิร์นแรก: ไม่จั่ว · max D +1 ฟื้น D เต็ม · Act phase · <b>ไม่มี Fight phase</b>\n" +
            "• เทิร์นถัดไป: จั่ว 1 ใบ โดยกดเด็คหลักของคุณที่มุมล่างซ้าย · max D +1 ฟื้น D เต็ม · Act phase · Fight phase · จบเทิร์น\n" +
            "• max D เพิ่มขึ้นเทิร์นละ 1 จนถึง <b>10</b> แล้วไม่เพิ่มอีก: D มีได้มากสุด 10 (เว้นแต่การ์ดจะเพิ่ม D สูงสุดให้)\n" +
            "• ปุ่มล่างขวาใช้เข้าสู่ Fight phase และจบเทิร์น (End phase)\n" +
            "• ทุกครั้งที่วนกลับมาผู้เล่นคนแรก (ตั้งแต่รอบ 2): Field ใบเดิมไปใต้ Field deck แล้วเปิดใบบนสุดแทน · ร้านค้าเปลี่ยนตาม Field\n\n" +
            "<b>G และร้านค้า</b>\n" +
            "• ฆ่ามอนสเตอร์ <b>ของฝ่ายตรงข้าม</b> ได้ด้วยวิธีใดก็ตาม ได้ <b>G</b> เท่ากับค่า D ของมัน · ของตัวเองตาย หรือตายเพราะ Field ไม่มีใครได้ G\n" +
            "• ร้านค้ามาพร้อม Field ทุกใบ: สุ่มของขาย 5 ชิ้น ไล่จากราคาถูกไปแพงเสมอ · กดบล็อก <b>SHOP</b> ข้างกระดาน (ขวา) เพื่อเปิด · ซื้อได้ในเทิร์นของคุณ ทุก phase\n" +
            "• ชิ้นที่ซื้อไปแล้วหมดจากร้านรอบนั้น ทั้งสองฝ่าย · ร้านใหม่สุ่มใหม่ อาจมีของเดิมให้ซื้ออีก · กระเป๋าใส่ได้ 8 ชิ้น เต็มแล้วซื้อไม่ได้จนกว่าจะใช้หรือทิ้ง\n\n" +
            "<b>Act phase</b>\n" +
            "• <b>ยูนิต</b> = Soul, มอนสเตอร์ และ Boss · ข้อความที่เขียนว่า <b>\"มอนสเตอร์\"</b> รวม Boss ด้วย เว้นแต่ข้อความนั้นจะบอกว่าไม่รวม\n" +
            "• อัญเชิญมอนสเตอร์ (จ่าย D) ลงช่องว่างใดก็ได้ในฝั่งเรา · ใช้ Action (จ่าย D) ได้ไม่จำกัดครั้ง\n" +
            "• <b>ไอเทม</b>: กดกระเป๋าของคุณ (มุมล่างซ้าย) เพื่อเปิดเมนูไอเทม · กด ใช้, ข้อมูล หรือ ทิ้ง · " +
            "ใช้ได้<b>เทิร์นละ 1 ชิ้น</b> ใน Act phase ฟรีไม่ใช้ D · <b>ใช้แล้วเทิร์นนั้นไม่มี Fight phase</b>: ปุ่มล่างขวาจะจบเทิร์นเลย · ทิ้งได้ในเทิร์นของคุณ ไม่จำกัด\n" +
            "• Action และไอเทมที่ใช้แล้วลง Actived zone · มอนสเตอร์ที่ตาย หรือถูกทิ้งจากมือ ลง Killed zone · เมื่อเงื่อนไข Boss สำเร็จ Boss จะถูกหงาย แล้วกดการ์ด Boss ของคุณ (ล่างซ้าย) เพื่ออัญเชิญได้ (จ่าย D)\n" +
            "• การ์ดที่ถูกใช้ ทั้งของคุณและของบอท จะขึ้นแสดงใบเต็มที่มุมขวาบนครู่หนึ่ง<b>ก่อน</b>เกิดผล เป้าหมายของการ์ดมีกรอบสีเหลือง ช่องที่จะอัญเชิญลงมีกรอบสีเขียว · ระหว่างที่การ์ดของคุณ หรือกับดักที่เพิ่งทำงาน กำลังแสดง เล่นต่อได้เลย แต่สิ่งที่กด<b>จะเข้าคิว</b> แล้วเกิดตามลำดับเมื่อแสดงจบ การ์ดแต่ละใบได้แสดงเต็มเวลา (หัวการ์ดบอกว่ามีกี่อย่างในคิว) · กดจบเทิร์นระหว่างนั้น เทิร์นของบอทจะเริ่มเมื่อคิวหมด · ถ้าถึงคิวแล้วทำไม่ได้ (เช่น เป้าหมายตายไปแล้ว) จะถูกยกเลิก\n\n" +
            "<b>Fight phase</b>\n" +
            "• มอนสเตอร์ทำได้ 1 อย่างต่อเทิร์น: <b>เคลื่อนที่</b> หรือ <b>โจมตี</b> · ตัวที่เพิ่งอัญเชิญเทิร์นนี้ทำอะไรไม่ได้ (เว้นแต่มี Swift)\n" +
            "• เคลื่อนที่: มอนสเตอร์ทุกตัวไปช่องว่างได้ 1 ช่องรอบตัว (3x3) เว้นแต่จะมีเอฟเฟกต์พิเศษ\n" +
            "• โจมตีเลือกเป้าไม่ได้: ยิงเป็นเส้นตรงไปข้างหน้า โดน<b>ยูนิตศัตรูตัวแรก</b>ในคอลัมน์นั้น (ยูนิตฝ่ายเราไม่บัง) ถ้าไม่มีอะไรในแนว โจมตีไม่ได้ · กดเป้าหมายที่มีกรอบสีเหลืองหนาเพื่อโจมตี\n" +
            "• ความเสียหาย = ATK ผู้โจมตี ณ ตอนโจมตี (+โบนัสจาก Field) · HP มอนสเตอร์ถึง 0 ลง Killed zone\n" +
            "• ATK บนยูนิตคือค่าตอนนี้ รวมเงื่อนไขของการ์ดแล้ว: <color=#b5e61d>สีเขียว</color> = สูงกว่าบนการ์ด · <color=#ff2a2a>สีแดง</color> = ต่ำกว่า · <color=#9b9bb0>สีเทา</color> = ตอนนี้โจมตีไม่ได้ (ยังเคลื่อนที่ได้)\n" +
            "• Soul (รูปหัวใจ) ใช้สกิลของสีตัวเองได้ 1 ครั้งต่อเทิร์น ด้วยปุ่มที่แถบ Soul เหนือ D (มุมขวาล่าง) · Soul สีแดงและสีเหลืองกดที่ตัว Soul แล้วเลือกช่องได้ด้วย\n\n" +
            SoulRules() +
            KeywordText.Rules() +
            "<b>สีบนหน้าจอ</b>\n" +
            "• <color=#00a2e8>สีฟ้า</color> = ฝั่งคุณ · <color=#ff6b6b>สีแดง</color> = ฝั่งบอท\n" +
            "• สิ่งที่กดได้: <color=#ff7f27>สีส้ม</color> = กดได้ ไม่บังคับ (ปุ่มทั่วไป, กระเป๋าเมื่อใช้ไอเทมได้, SHOP เมื่อซื้อของได้, Boss ที่อัญเชิญได้, zone ที่มีการ์ดให้ดู) · <color=#ea79c8>สีชมพู</color> = ต้องกดเพื่อไปต่อ: เด็คหลักตอนจั่ว, ปุ่มล่างขวาเมื่อไม่เหลืออะไรให้ทำแล้ว\n" +
            "• ทั้งสองสีเปลี่ยนเป็น<color=#ffff00>สีเหลือง</color>เมื่อชี้หรือกดค้าง\n" +
            "• <color=#ffff00>กรอบสีเหลือง</color> = เป้าหมายที่โจมตีหรือใช้การ์ดใส่ได้ และช่องที่ย้ายไปได้ · ชี้ที่เป้าหมาย ช่องนั้นจะ<color=#ffffff>กะพริบ: ค่อย ๆ ขาวขึ้นแล้วจางลง</color> · " +
            "<color=#9b9bb0>กรอบสีเทาจาง</color> = ช่องที่เลือกไม่ได้ ขณะเลือกเป้าหมาย · <color=#b5e61d>กรอบสีเขียว</color> = ช่องที่อัญเชิญลงได้\n\n" +
            "<b>ดูรายละเอียด</b>\n" +
            "• ชี้หรือเลือกการ์ด/ยูนิต เพื่อดูการ์ดใบเต็มที่มุมขวาบน · ชี้ค้างที่เด็ค, Boss หรือการ์ด Field ทางซ้ายเพื่อดูคำอธิบาย\n" +
            "• <b>Killed zone</b> และ <b>Actived zone</b> ของแต่ละฝ่ายอยู่สองข้างกระดาน (ของบอทด้านบน ของคุณด้านล่าง) · ชี้ค้างเพื่อดูจำนวนการ์ด · " +
            "กดเพื่อดูการ์ดทุกใบใน zone นั้น ใบล่าสุดอยู่ซ้ายบน · ชี้ที่การ์ดเพื่อดูใบเต็ม · ปิดด้วยปุ่ม ปิด หรือกด zone เดิมซ้ำ\n" +
            "• <b>Field zone</b> (Field deck และการ์ด Field ทางซ้าย) ดูได้แบบเดียวกัน: การ์ดที่หงายอยู่มีกรอบสีเหลือง ที่เหลือคือการ์ดที่คว่ำอยู่ เรียงตามชื่อ ไม่ใช่ตามลำดับในกอง\n\n" +
            "<b>ข้อสมมติที่ต้นแบบนี้ตัดสินใจเอง (แก้ได้ใน Rules.cs)</b>\n" +
            "• ยูนิตอยู่ได้เฉพาะฝั่งของตัวเอง (AllowCrossing = false)\n" +
            "• แนวโจมตีเป็นเส้นตรงไกลเท่าไรก็ได้ (AttackMode = Line) · ยูนิตฝ่ายเราไม่บังแนวยิง (FriendlyBlock = false)\n" +
            "• Dog Bone ใช้ได้กับยูนิตฝ่ายเราที่ HP ไม่เต็ม · ไม่มีลิมิตการ์ดในมือ\n" +
            "• ไอเทมมาจากร้านค้า ใช้จากกระเป๋า (ItemShop = true, กระเป๋า BagSize = 8, ร้าน ShopSize = 5) · ปิดได้: ไม่มี G และร้านค้า ไอเทมกลับไปอยู่ในไอเทมเด็ค จั่วเข้ามือแล้วใช้ได้ไม่จำกัดแบบต้นแบบ";
    }
}
