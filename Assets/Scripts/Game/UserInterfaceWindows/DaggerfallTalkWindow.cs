// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Michael Rauter (Nystul)
// Contributors:    Numidium, TheExceptionist
// 
// Notes:
//

using UnityEngine;
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game;

using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Utility.AssetInjection;
using DaggerfallWorkshop.Game.Player;

namespace DaggerfallWorkshop.Game.UserInterface
{
    public class DaggerfallTalkWindow : DaggerfallPopupWindow
    {
        protected const string talkWindowImgName    = "TALK01I0.IMG";
        protected const string talkCategoriesImgName = "TALK02I0.IMG";
        protected const string highlightedOptionsImgName = "TALK03I0.IMG";

        protected const string portraitImgName = "TFAC00I0.RCI";
        protected const string facesImgName = "FACES.CIF";

        protected const string greenArrowsTextureName = "INVE06I0.IMG";       // Green up/down arrows when more items available
        protected const string redArrowsTextureName = "INVE07I0.IMG";         // Red up/down arrows when no more items available

        //const int maxNumTopicsShown = 13; // max number of items displayed in scrolling area of topics list
        const int maxNumCharactersOfTopicShown = 20; // max number of characters of a topic displayed in scrolling area of topics list

        //const int maxNumAnswerLinesShown = 15; // max number of lines displayed in scrolling area of answers

        protected Color textcolorPlayerSays = new Color(0.698f, 0.812f, 1.0f);

        //Color textcolorQuestionHighlighted = new Color(0.8f, 0.9f, 1.0f);
        protected Color textcolorHighlighted = Color.white;

        protected Color textcolorQuestionBackgroundModernConversationStyle = new Color(0.3f, 0.35f, 0.43f); // new Color(0.23f, 0.27f, 0.33f);
        protected Color textcolorAnswerBackgroundModernConversationStyle = new Color(0.32f, 0.31f, 0.06f); //  default text r: 243 (0.95f), g: 239 (0.93f), b: 44 (0.17)

        protected Color textcolorCaptionGotoParentList = new Color(0.698f, 0.812f, 1.0f);
        //Color textcolorCaptionGotoParentListHighlighted = Color.white;

        protected const float textScaleModernConversationStyle = 0.8f;
        protected const float textBlockSizeModernConversationStyle = 0.75f;
        /// <summary>Top/bottom inset inside yellow/blue Talk speech bubbles so text never clips the edge.</summary>
        protected const float conversationBubbleVerticalPadding = 2f;

        protected enum TalkOption {
            None,
            TellMeAbout,
            WhereIs
        };
        protected TalkOption selectedTalkOption = TalkOption.WhereIs;
        protected TalkOption talkOptionLastUsed = TalkOption.None;

        protected enum TalkCategory
        {
            None,
            Location,
            People,
            Things,
            Work
        };
        protected TalkCategory selectedTalkCategory = TalkCategory.Location;
        protected TalkCategory talkCategoryLastUsed = TalkCategory.None;

        public enum FacePortraitArchive
        {
            CommonFaces, // mobile npcs, common static npcs
            SpecialFaces  // story npcs and special npcs
        }

        public enum TalkTone
        {
            Polite,
            Normal,
            Blunt
        };
        protected TalkTone selectedTalkTone = TalkTone.Normal;

        static public int TalkToneToIndex(TalkTone talkTone)
        {
            switch (talkTone)
            {
                case TalkTone.Polite:
                    return 0;
                default:
                case TalkTone.Normal:
                    return 1;
                case TalkTone.Blunt:
                    return 2;
            }
        }

        protected bool isSetup = false;

        protected List<TalkManager.ListItem> listCurrentTopics; // current topic list metadata of displayed topic list in topic frame

        protected Texture2D textureBackground;        
        protected Texture2D textureHighlightedOptions;
        protected Texture2D textureGrayedOutCategories;
        protected Texture2D texturePortrait;

        protected Panel panelNameNPC;
        protected TextLabel labelNameNPC = null;
        protected TextLabel labelAttitudeNPC = null;

        protected Texture2D textureTellMeAboutGrayedOut; // tried without this texture by just setting button background to null, but then pixel-perfect fit is no longer achieved
        protected Texture2D textureWhereIsGrayedOut; // tried without this texture by just setting button background to null, but then pixel-perfect fit is no longer achieved
        protected Texture2D textureTellMeAboutHighlighted;
        protected Texture2D textureWhereIsHighlighted;

        protected Texture2D textureCategoryLocationGrayedOut;
        protected Texture2D textureCategoryPersonGrayedOut;
        protected Texture2D textureCategoryThingGrayedOut;
        protected Texture2D textureCategoryWorkGrayedOut;
        protected Texture2D textureCategoryLocationHighlighted; // tried without this texture by just setting button background to null, but then pixel-perfect fit is no longer achieved
        protected Texture2D textureCategoryPersonHighlighted; // tried without this texture by just setting button background to null, but then pixel-perfect fit is no longer achieved
        protected Texture2D textureCategoryThingHighlighted; // tried without this texture by just setting button background to null, but then pixel-perfect fit is no longer achieved
        protected Texture2D textureCategoryWorkHighlighted; // tried without this texture by just setting button background to null, but then pixel-perfect fit is no longer achieved

        protected Color[] colorsTellMeAboutGrayedOut;
        protected Color[] colorsWhereIsGrayedOut;
        protected Color[] colorsTellMeAboutHighlighted;
        protected Color[] colorsWhereIsHighlighted;

        protected Color[] colorsCategoryLocationGrayedOut;
        protected Color[] colorsCategoryPeopleGrayedOut;
        protected Color[] colorsCategoryThingGrayedOut;
        protected Color[] colorsCategoryWorkGrayedOut;
        protected Color[] colorsCategoryLocationHighlighted;
        protected Color[] colorsCategoryPeopleHighlighted;
        protected Color[] colorsCategoryThingHighlighted;
        protected Color[] colorsCategoryWorkHighlighted;


        protected Panel mainPanel;

        protected TextLabel textlabelPlayerSays;
        protected string currentQuestion = "";
        protected int selectionIndexLastUsed = -1;

        // alignment stuff for portrait
        protected Panel panelPortrait = null;
        protected Vector2 panelPortraitPos = new Vector2(119, 65);
        protected Vector2 panelPortraitSize = new Vector2(64f, 64f);

        // alignment stuff for checkbox buttons
        protected Panel panelTone; // used as selection marker
        protected Vector2 panelTonePolitePos = new Vector2(258, 18);
        protected Vector2 panelToneNormalPos = new Vector2(258, 28);
        protected Vector2 panelToneBluntPos = new Vector2(258, 38);
        protected Vector2 panelToneSize = new Vector2(6f, 6f);
        protected Color32 toggleColor = new Color32(162, 36, 12, 255);

        // positioning rects for checkbox buttons
        protected Rect rectButtonTonePolite = new Rect(258, 18, 6, 6);
        protected Rect rectButtonToneNormal = new Rect(258, 28, 6, 6);
        protected Rect rectButtonToneBlunt = new Rect(258, 38, 6, 6);

        // normal buttons
        protected Button buttonTellMeAbout;
        protected Button buttonWhereIs;
        protected Button buttonCategoryLocation;
        protected Button buttonCategoryPerson;
        protected Button buttonCategoryThings;
        protected Button buttonCategoryWork;
        protected Button buttonTopicUp;
        protected Button buttonTopicDown;
        protected Button buttonTopicLeft;
        protected Button buttonTopicRight;
        protected Button buttonConversationUp;
        protected Button buttonConversationDown;
        protected Button buttonOkay;
        protected Button buttonGoodbye;
        protected Button buttonLogbook;

        // checkbox buttons
        protected Button buttonCheckboxTonePolite;
        protected Button buttonCheckboxToneNormal;
        protected Button buttonCheckboxToneBlunt;

        protected int toneLastUsed = -1;

        // position rect of arrow images is src image
        protected DFSize arrowsFullSize = new DFSize(9, 152);
        protected Rect upArrowRectInSrcImg = new Rect(0, 0, 9, 16);
        protected Rect downArrowRectInSrcImg = new Rect(0, 136, 9, 16);

        // topic listbox and layout, scrollbar/slider and parameters
        protected ListBox listboxTopic;
        protected Rect rectButtonTopicUp = new Rect(102, 69, 9, 16);
        protected Rect rectButtonTopicDown = new Rect(102, 161, 9, 16);
        protected Rect rectButtonTopicLeft = new Rect(4, 177, 16, 9);
        protected Rect rectButtonTopicRight = new Rect(86, 177, 16, 9);
        protected VerticalScrollBar verticalScrollBarTopic = null;
        protected HorizontalSlider horizontalSliderTopic = null;
        //int lengthOfLongestItemInListBox;
        protected int widthOfLongestItemInListBox;

        // textures of green/red arrow buttons for topic frame
        protected Texture2D arrowTopicUpRed;
        protected Texture2D arrowTopicUpGreen;
        protected Texture2D arrowTopicDownRed;
        protected Texture2D arrowTopicDownGreen;
        protected Texture2D arrowTopicLeftRed;
        protected Texture2D arrowTopicLeftGreen;
        protected Texture2D arrowTopicRightRed;
        protected Texture2D arrowTopicRightGreen;

        // conversation listbox and layout, scrollbar
        protected ListBox listboxConversation = null;
        protected Rect rectButtonConversationUp = new Rect(303, 64, 9, 16);
        protected Rect rectButtonConversationDown = new Rect(303, 176, 9, 16);
        protected VerticalScrollBar verticalScrollBarConversation = null;

        // green/red arrow buttons for conversation frame
        protected Texture2D arrowConversationUpRed;
        protected Texture2D arrowConversationUpGreen;
        protected Texture2D arrowConversationDownRed;
        protected Texture2D arrowConversationDownGreen;

        // used to guard execution of function SelectTopicFromTopicList - see this function for more detail why this guarding is necessary
        protected bool inListboxTopicContentUpdate = false;

        protected bool suppressTalk = false;
        protected string suppressTalkMessage = string.Empty;

        // Used to store indexes of copied talk fragments so they can be entered into Notebook in chronological order
        protected List<int> copyIndexes;

        protected bool isCloseWindowDeferred = false;

        // Right-hand contextual follow-up choices (modern quest leads / accept-decline).
        const string ConversationFollowUpTag = "modern_followup";
        static readonly Color FollowUpTextColor = new Color(0.95f, 0.88f, 0.55f, 1f);
        static readonly Color FollowUpSelectedColor = new Color(1.0f, 0.98f, 0.88f, 1f);
        static readonly Color LogbookConfirmColor = new Color(0.35f, 0.55f, 0.28f, 0.85f);
        readonly List<TalkManager.ListItem> conversationFollowUpTopics = new List<TalkManager.ListItem>(4);
        readonly List<int> conversationFollowUpIndexes = new List<int>(4);
        int conversationFollowUpCursor = -1;
        bool gamepadFocusConversationFollowUps;
        float logbookConfirmUntil;
        Color logbookDefaultBackground = Color.clear;
        bool logbookDefaultBackgroundCached;

        public DaggerfallTalkWindow(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null)
            : base(uiManager, previous)
        {
        }

        public override void OnPush()
        {
            base.OnPush();

            // Racial override can suppress talk
            // We still setup and push window normally, actual suppression is done in Update()
            MagicAndEffects.MagicEffects.RacialOverrideEffect racialOverride = GameManager.Instance.PlayerEffectManager.GetRacialOverrideEffect();
            if (racialOverride != null)
                suppressTalk = racialOverride.GetSuppressTalk(out suppressTalkMessage);

            copyIndexes = new List<int>();
            if (listboxTopic != null)
                listboxTopic.ClearItems();

            SetStartConversation();

            // Reset scrollbars
            if (verticalScrollBarTopic != null)
                verticalScrollBarTopic.ScrollIndex = 0;
            if (horizontalSliderTopic != null)
                horizontalSliderTopic.ScrollIndex = 0;
            if (verticalScrollBarTopic != null && horizontalSliderTopic != null)
                UpdateScrollBarsTopic();
            if (verticalScrollBarConversation != null)
            {
                verticalScrollBarConversation.ScrollIndex = 0;
                UpdateScrollBarConversation();
            }

            if (textlabelPlayerSays != null)
                textlabelPlayerSays.Text = "";
            
            if (isSetup)
            {
                SetTalkModeWhereIs();
                talkCategoryLastUsed = TalkCategory.None; // enforce that function SetTalkCategoryLocation does not skip itself and updated its topic list
                SetTalkCategoryLocation();
            }

            selectedTalkOption = TalkOption.WhereIs;
            selectedTalkCategory = TalkCategory.Location;
            talkCategoryLastUsed = TalkCategory.None;
            talkOptionLastUsed = TalkOption.None;
            toneLastUsed = -1;
            currentQuestion = "";
        }

        public override void OnPop()
        {
            base.OnPop();
            OrganicTalkDiscovery.OnTalkClosed();

            controllerLegendWanted = false;
            if (controllerLegendBar != null)
                controllerLegendBar.Enabled = false;
            if (topicSelectionHighlight != null)
                topicSelectionHighlight.Enabled = false;
            if (topicSelectionAccent != null)
                topicSelectionAccent.Enabled = false;

            // Send any copied conversation text to notebook
            copyIndexes.Sort();
            List<TextFile.Token> copiedEntries = new List<TextFile.Token>(copyIndexes.Count);
            int prev = -1;
            foreach (int idx in copyIndexes)
            {
                if (idx - prev != 1 && prev > -1)
                    copiedEntries.Add(new TextFile.Token());
                TextFile.Token entry = new TextFile.Token();
                ListBox.ListItem item = listboxConversation.GetItem(idx);
                bool question = (item.textColor == DaggerfallUI.DaggerfallQuestionTextColor || item.textColor == textcolorQuestionBackgroundModernConversationStyle);
                entry.formatting = question ? TextFile.Formatting.TextQuestion : TextFile.Formatting.TextAnswer;
                entry.text = item.textLabel.Text;
                copiedEntries.Add(entry);
                prev = idx;
            }
            GameManager.Instance.PlayerEntity.Notebook.AddNote(copiedEntries);
        }

        // Full-width ParentPanel bottom letterbox controller legend (PR #62/#65 pattern).
        static readonly Color ControllerLegendBg = new Color(0.07f, 0.07f, 0.09f, 1f);
        static readonly Color ControllerLegendGold = new Color(0.85f, 0.68f, 0.25f, 0.85f);
        static readonly Color ControllerLegendText = new Color(0.95f, 0.92f, 0.78f, 1f);
        Panel controllerLegendBar;
        Panel controllerLegendAccent;
        TextLabel controllerLegendLabel;
        bool controllerLegendAdded;
        string controllerLegendText = string.Empty;
        bool controllerLegendWanted;

        // Topic-list selection highlight (amber fill + gold left accent).
        static readonly Color TopicHighlightFill = new Color(0.85f, 0.68f, 0.22f, 0.30f);
        static readonly Color TopicHighlightAccent = new Color(0.95f, 0.80f, 0.32f, 0.90f);
        static readonly Color TopicSelectedCream = new Color(1.0f, 0.98f, 0.88f, 1.0f);
        Panel topicSelectionHighlight;
        Panel topicSelectionAccent;

        public override void Update()
        {
            base.Update();

            // Close window immediately if talk suppressed
            if (suppressTalk)
            {
                CloseWindow();
                if (!string.IsNullOrEmpty(suppressTalkMessage))
                    DaggerfallUI.MessageBox(suppressTalkMessage);
                return;
            }

            ApplyControllerLegendLayout();
            UpdateTopicSelectionHighlight();
            RefreshLogbookControllerLabel();
            TickLogbookConfirm();
        }

        /// <summary>
        /// COPY TO LOGBOOK is baked into the stone Talk background artwork; buttonLogbook is only
        /// a transparent hit-box. Never draw label text over those letters (double-rendered mess).
        /// Controller footer already shows "X Logbook"; GamepadCopySelectedToLogbook still works
        /// whenever an NPC reply is showing.
        /// </summary>
        void RefreshLogbookControllerLabel()
        {
            if (buttonLogbook == null)
                return;

            if (!string.IsNullOrEmpty(buttonLogbook.Label.Text))
                buttonLogbook.Label.Text = string.Empty;
        }

        public virtual void UpdateListboxTopic()
        {               
            if (listboxTopic != null)
            {
                string oldTopic = listboxTopic.SelectedIndex >= 0 ? listboxTopic.SelectedItem : null;
                if (selectedTalkOption == TalkOption.TellMeAbout)
                {
                    OrganicTalkDiscovery.EnsureFollowUpTopicsInjected();
                    SetListboxTopics(ref listboxTopic, TalkManager.Instance.ListTopicTellMeAbout);
                }
                else if (selectedTalkOption == TalkOption.WhereIs)
                {
                    if (selectedTalkCategory == TalkCategory.Location)
                        SetListboxTopics(ref listboxTopic, TalkManager.Instance.ListTopicLocation);
                    else if (selectedTalkCategory == TalkCategory.People)
                        SetListboxTopics(ref listboxTopic, TalkManager.Instance.ListTopicPerson);
                    else if (selectedTalkCategory == TalkCategory.Things)
                        SetListboxTopics(ref listboxTopic, TalkManager.Instance.ListTopicThings);
                }
                if (oldTopic != null)
                    listboxTopic.SelectedIndex = listboxTopic.FindIndex(oldTopic);
                UpdateQuestion(listboxTopic.SelectedIndex);
            }                
        }

        public virtual void SetNPCPortrait(FacePortraitArchive facePortraitArchive, int recordId)
        {
            // Load npc portrait
            string imageName = facePortraitArchive == FacePortraitArchive.CommonFaces ? portraitImgName : facesImgName;
            if (!TextureReplacement.TryImportCifRci(imageName, recordId, 0, false, out texturePortrait))
            {
                CifRciFile rciFile = new CifRciFile(Path.Combine(DaggerfallUnity.Instance.Arena2Path, imageName), FileUsage.UseMemory, false);
                rciFile.LoadPalette(Path.Combine(DaggerfallUnity.Instance.Arena2Path, rciFile.PaletteName));
                DFBitmap bitmap = rciFile.GetDFBitmap(recordId, 0);
                texturePortrait = new Texture2D(bitmap.Width, bitmap.Height, TextureFormat.ARGB32, false);
                texturePortrait.SetPixels32(rciFile.GetColor32(bitmap, 0));
                texturePortrait.Apply(false, false); // make readable
            }

            texturePortrait.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            if (!texturePortrait)
            {
                Debug.LogError(string.Format("Failed to load portrait image {0} for talk window", texturePortrait));
                CloseWindow();
                return;
            }

            if (panelPortrait != null)
                panelPortrait.BackgroundTexture = texturePortrait;
        }

        public virtual void UpdateNameNPC()
        {
            if (labelNameNPC != null)
            {
                labelNameNPC.Text = TalkManager.Instance.NameNPC;
            }
            RefreshAttitudeIndicator();
        }

        /// <summary>
        /// Compact disposition pill under/beside the NPC name (Warm / Friendly / Neutral / Wary / Cold).
        /// </summary>
        public virtual void RefreshAttitudeIndicator()
        {
            if (labelAttitudeNPC == null || TalkManager.Instance == null)
                return;

            int reaction = TalkManager.Instance.ReactionToPlayer;
            string tier;
            Color tint;
            if (reaction >= 30)
            {
                tier = "Warm";
                tint = new Color(0.72f, 0.82f, 0.42f, 1f); // soft gold/green
            }
            else if (reaction >= 10)
            {
                tier = "Friendly";
                tint = new Color(0.45f, 0.78f, 0.48f, 1f); // soft green
            }
            else if (reaction >= -9)
            {
                tier = "Neutral";
                tint = new Color(0.62f, 0.58f, 0.52f, 1f); // muted warm gray
            }
            else if (reaction >= -29)
            {
                tier = "Wary";
                tint = new Color(0.88f, 0.68f, 0.32f, 1f); // soft amber
            }
            else
            {
                tier = "Cold";
                tint = new Color(0.78f, 0.38f, 0.36f, 1f); // muted red
            }

            labelAttitudeNPC.Text = "Attitude: " + tier;
            labelAttitudeNPC.TextColor = tint;
        }

        protected override void Setup()
        {
            base.Setup();

            ParentPanel.BackgroundColor = ScreenDimColor;

            textureBackground = DaggerfallUI.GetTextureFromImg(talkWindowImgName, TextureFormat.ARGB32, false);
            textureBackground.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            if (!textureBackground)
            {
                Debug.LogError(string.Format("Failed to load background image {0} for talk window", talkWindowImgName));
                CloseWindow();
                return;
            }

            mainPanel = DaggerfallUI.AddPanel(NativePanel, AutoSizeModes.None);
            mainPanel.BackgroundTexture = textureBackground;
            //mainPanel.Size = new Vector2(textureBackground.width, textureBackground.height);
            mainPanel.Size = new Vector2(320, 200); // reference size is always vanilla df resolution
            mainPanel.HorizontalAlignment = HorizontalAlignment.Center;
            mainPanel.VerticalAlignment = VerticalAlignment.Middle;
            mainPanel.BackgroundColor = Color.black;

            panelPortrait = DaggerfallUI.AddPanel(new Rect(panelPortraitPos, panelPortraitSize), NativePanel);
            panelPortrait.BackgroundTexture = texturePortrait;

            panelNameNPC = DaggerfallUI.AddPanel(mainPanel, AutoSizeModes.None);
            panelNameNPC.Position = new Vector2(117, 52);
            panelNameNPC.Size = new Vector2(197, 14);

            labelNameNPC = new TextLabel();
            labelNameNPC.Position = new Vector2(0, 0);
            labelNameNPC.Size = new Vector2(197, 8);
            labelNameNPC.Name = "label_npcName";
            labelNameNPC.MaxCharacters = -1;
            // Left-align with attitude so the pair reads as a name + disposition, not a floating word.
            labelNameNPC.HorizontalAlignment = HorizontalAlignment.Left;
            labelNameNPC.VerticalAlignment = VerticalAlignment.None;
            panelNameNPC.Components.Add(labelNameNPC);

            labelAttitudeNPC = new TextLabel();
            labelAttitudeNPC.Position = new Vector2(0, 8);
            labelAttitudeNPC.Size = new Vector2(197, 6);
            labelAttitudeNPC.Name = "label_npcAttitude";
            labelAttitudeNPC.MaxCharacters = -1;
            labelAttitudeNPC.TextScale = 0.7f;
            labelAttitudeNPC.HorizontalAlignment = HorizontalAlignment.Left;
            labelAttitudeNPC.VerticalAlignment = VerticalAlignment.None;
            labelAttitudeNPC.ShadowColor = Color.clear;
            panelNameNPC.Components.Add(labelAttitudeNPC);

            UpdateNameNPC();

            // Load talk options highlight texture
            textureHighlightedOptions = DaggerfallUI.GetTextureFromImg(highlightedOptionsImgName, TextureFormat.ARGB32, false);
            textureHighlightedOptions.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            if (!textureHighlightedOptions)
            {
                Debug.LogError(string.Format("Failed to load highlighted options image {0} for talk window", highlightedOptionsImgName));
                CloseWindow();
                return;
            }

            // Load talk categories highlight texture

            textureGrayedOutCategories = DaggerfallUI.GetTextureFromImg(talkCategoriesImgName, TextureFormat.ARGB32, false);
            textureGrayedOutCategories.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            if (!textureGrayedOutCategories)
            {
                Debug.LogError(string.Format("Failed to load grayed-out categories image {0} for talk window", textureGrayedOutCategories));
                CloseWindow();
                return;
            }

            colorsTellMeAboutGrayedOut = textureBackground.GetPixels((int)(4 * (textureBackground.width / 320f)), (int)((200 - 4 - 10) * (textureBackground.height / 200f)), (int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)));
            colorsWhereIsGrayedOut = textureBackground.GetPixels((int)(4 * (textureBackground.width / 320f)), (int)((200 - 14 - 10) * (textureBackground.height / 200f)), (int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)));

            colorsTellMeAboutHighlighted = textureHighlightedOptions.GetPixels(0, textureHighlightedOptions.height/2, textureHighlightedOptions.width, textureHighlightedOptions.height/2);            
            colorsWhereIsHighlighted = textureHighlightedOptions.GetPixels(0, 0, textureHighlightedOptions.width, textureHighlightedOptions.height/2);

            colorsCategoryLocationGrayedOut = textureGrayedOutCategories.GetPixels(0, textureGrayedOutCategories.height * 3 / 4, textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4);
            colorsCategoryPeopleGrayedOut = textureGrayedOutCategories.GetPixels(0, textureGrayedOutCategories.height * 2 / 4, textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4);
            colorsCategoryThingGrayedOut = textureGrayedOutCategories.GetPixels(0, textureGrayedOutCategories.height / 4, textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4);
            colorsCategoryWorkGrayedOut = textureGrayedOutCategories.GetPixels(0, 0, textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4);

            colorsCategoryLocationHighlighted = textureBackground.GetPixels((int)(4 * (textureBackground.width / 320f)), (int)((200 - 26 - 10) * (textureBackground.height / 200f)), (int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)));
            colorsCategoryPeopleHighlighted = textureBackground.GetPixels((int)(4 * (textureBackground.width / 320f)), (int)((200 - 36 - 10) * (textureBackground.height / 200f)), (int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)));
            colorsCategoryThingHighlighted = textureBackground.GetPixels((int)(4 * (textureBackground.width / 320f)), (int)((200 - 46 - 10) * (textureBackground.height / 200f)), (int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)));
            colorsCategoryWorkHighlighted = textureBackground.GetPixels((int)(4 * (textureBackground.width / 320f)), (int)((200 - 56 - 10) * (textureBackground.height / 200f)), (int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)));

#if UNITY_ANDROID && !UNITY_EDITOR
            textureTellMeAboutGrayedOut = new Texture2D((int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)), TextureFormat.ARGB32, false);
            textureTellMeAboutGrayedOut.SetPixels(colorsTellMeAboutGrayedOut);
            textureTellMeAboutGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureTellMeAboutGrayedOut.Apply(false, false);
            textureWhereIsGrayedOut = new Texture2D((int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)), TextureFormat.ARGB32, false);
            textureWhereIsGrayedOut.SetPixels(colorsWhereIsGrayedOut);
            textureWhereIsGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureWhereIsGrayedOut.Apply(false, false);

            textureTellMeAboutHighlighted = new Texture2D(textureHighlightedOptions.width, textureHighlightedOptions.height/2, TextureFormat.ARGB32, false);
            textureTellMeAboutHighlighted.SetPixels(colorsTellMeAboutHighlighted);
            textureTellMeAboutHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureTellMeAboutHighlighted.Apply(false, false);
            textureWhereIsHighlighted = new Texture2D(textureHighlightedOptions.width, textureHighlightedOptions.height / 2, TextureFormat.ARGB32, false);
            textureWhereIsHighlighted.SetPixels(colorsWhereIsHighlighted);
            textureWhereIsHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureWhereIsHighlighted.Apply(false, false);

            textureCategoryLocationGrayedOut = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryLocationGrayedOut.SetPixels(colorsCategoryLocationGrayedOut);
            textureCategoryLocationGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryLocationGrayedOut.Apply(false, false);
            textureCategoryPersonGrayedOut = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryPersonGrayedOut.SetPixels(colorsCategoryPeopleGrayedOut);
            textureCategoryPersonGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryPersonGrayedOut.Apply(false, false);
            textureCategoryThingGrayedOut = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryThingGrayedOut.SetPixels(colorsCategoryThingGrayedOut);
            textureCategoryThingGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryThingGrayedOut.Apply(false, false);
            textureCategoryWorkGrayedOut = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryWorkGrayedOut.SetPixels(colorsCategoryWorkGrayedOut);
            textureCategoryWorkGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryWorkGrayedOut.Apply(false, false);

            textureCategoryLocationHighlighted = new Texture2D((int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)), TextureFormat.ARGB32, false);
            textureCategoryLocationHighlighted.SetPixels(colorsCategoryLocationHighlighted);
            textureCategoryLocationHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryLocationHighlighted.Apply(false, false);
            textureCategoryPersonHighlighted = new Texture2D((int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)), TextureFormat.ARGB32, false);
            textureCategoryPersonHighlighted.SetPixels(colorsCategoryPeopleHighlighted);
            textureCategoryPersonHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryPersonHighlighted.Apply(false, false);
            textureCategoryThingHighlighted = new Texture2D((int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)), TextureFormat.ARGB32, false);
            textureCategoryThingHighlighted.SetPixels(colorsCategoryThingHighlighted);
            textureCategoryThingHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryThingHighlighted.Apply(false, false);
            textureCategoryWorkHighlighted = new Texture2D((int)(107 * (textureBackground.width / 320f)), (int)(10 * (textureBackground.height / 200f)), TextureFormat.ARGB32, false);
            textureCategoryWorkHighlighted.SetPixels(colorsCategoryWorkHighlighted);
            textureCategoryWorkHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryWorkHighlighted.Apply(false, false);
#else
            textureTellMeAboutGrayedOut = new Texture2D(textureHighlightedOptions.width, textureHighlightedOptions.height / 2, TextureFormat.ARGB32, false);
            textureTellMeAboutGrayedOut.SetPixels(colorsTellMeAboutGrayedOut);
            textureTellMeAboutGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureTellMeAboutGrayedOut.Apply(false, false);
            textureWhereIsGrayedOut = new Texture2D(textureHighlightedOptions.width, textureHighlightedOptions.height / 2, TextureFormat.ARGB32, false);
            textureWhereIsGrayedOut.SetPixels(colorsWhereIsGrayedOut);
            textureWhereIsGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureWhereIsGrayedOut.Apply(false, false);

            textureTellMeAboutHighlighted = new Texture2D(textureHighlightedOptions.width, textureHighlightedOptions.height/2, TextureFormat.ARGB32, false);
            textureTellMeAboutHighlighted.SetPixels(colorsTellMeAboutHighlighted);
            textureTellMeAboutHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureTellMeAboutHighlighted.Apply(false, false);
            textureWhereIsHighlighted = new Texture2D(textureHighlightedOptions.width, textureHighlightedOptions.height / 2, TextureFormat.ARGB32, false);
            textureWhereIsHighlighted.SetPixels(colorsWhereIsHighlighted);
            textureWhereIsHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureWhereIsHighlighted.Apply(false, false);

            textureCategoryLocationGrayedOut = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryLocationGrayedOut.SetPixels(colorsCategoryLocationGrayedOut);
            textureCategoryLocationGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryLocationGrayedOut.Apply(false, false);
            textureCategoryPersonGrayedOut = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryPersonGrayedOut.SetPixels(colorsCategoryPeopleGrayedOut);
            textureCategoryPersonGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryPersonGrayedOut.Apply(false, false);
            textureCategoryThingGrayedOut = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryThingGrayedOut.SetPixels(colorsCategoryThingGrayedOut);
            textureCategoryThingGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryThingGrayedOut.Apply(false, false);
            textureCategoryWorkGrayedOut = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryWorkGrayedOut.SetPixels(colorsCategoryWorkGrayedOut);
            textureCategoryWorkGrayedOut.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryWorkGrayedOut.Apply(false, false);

            textureCategoryLocationHighlighted = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryLocationHighlighted.SetPixels(colorsCategoryLocationHighlighted);
            textureCategoryLocationHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryLocationHighlighted.Apply(false, false);
            textureCategoryPersonHighlighted = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryPersonHighlighted.SetPixels(colorsCategoryPeopleHighlighted);
            textureCategoryPersonHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryPersonHighlighted.Apply(false, false);
            textureCategoryThingHighlighted = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryThingHighlighted.SetPixels(colorsCategoryThingHighlighted);
            textureCategoryThingHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryThingHighlighted.Apply(false, false);
            textureCategoryWorkHighlighted = new Texture2D(textureGrayedOutCategories.width, textureGrayedOutCategories.height / 4, TextureFormat.ARGB32, false);
            textureCategoryWorkHighlighted.SetPixels(colorsCategoryWorkHighlighted);
            textureCategoryWorkHighlighted.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            textureCategoryWorkHighlighted.Apply(false, false);
#endif
            textlabelPlayerSays = new TextLabel();
            textlabelPlayerSays.Position = new Vector2(123, 8);
            textlabelPlayerSays.Size = new Vector2(124, 38);
            textlabelPlayerSays.Name = "label_player_says";
            textlabelPlayerSays.MaxWidth = (int)textlabelPlayerSays.Size.x;
            textlabelPlayerSays.MaxCharacters = -1;
            textlabelPlayerSays.WrapText = true;
            textlabelPlayerSays.WrapWords = true;
            textlabelPlayerSays.TextColor = textcolorPlayerSays;
            mainPanel.Components.Add(textlabelPlayerSays);                   

            // Selection highlight panels sit behind the topic list (drawn first).
            topicSelectionHighlight = new Panel
            {
                BackgroundColor = TopicHighlightFill,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Enabled = false
            };
            topicSelectionAccent = new Panel
            {
                BackgroundColor = TopicHighlightAccent,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Enabled = false
            };
            mainPanel.Components.Add(topicSelectionHighlight);
            mainPanel.Components.Add(topicSelectionAccent);

            listboxTopic = new ListBox();
            listboxTopic.OnScroll += ListBoxTopic_OnScroll;
            listboxTopic.Position = new Vector2(6, 71);
            listboxTopic.Size = new Vector2(94, 104);
            //listboxTopic.RowsDisplayed = maxNumTopicsShown;
            listboxTopic.MaxCharacters = -1;
            listboxTopic.RowSpacing = 0;
            listboxTopic.Name = "list_topic";
            listboxTopic.EnabledHorizontalScroll = true;
            listboxTopic.VerticalScrollMode = ListBox.VerticalScrollModes.PixelWise;
            listboxTopic.HorizontalScrollMode = ListBox.HorizontalScrollModes.PixelWise;
            listboxTopic.RectRestrictedRenderArea = new Rect(listboxTopic.Position, listboxTopic.Size);
            listboxTopic.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.ParentCoordinates;
            //SetListItems(ref listboxTopic, ref listTopicLocation);
            listboxTopic.OnUseSelectedItem += ListboxTopic_OnUseSelectedItem;
            listboxTopic.OnSelectItem += ListboxTopic_OnSelectItem;
            listboxTopic.AlwaysAcceptKeyboardInput = true;
            mainPanel.Components.Add(listboxTopic);

            // Cut out red up/down arrows (topic)
            Texture2D redArrowsTexture = ImageReader.GetTexture(redArrowsTextureName);
            arrowTopicUpRed = ImageReader.GetSubTexture(redArrowsTexture, upArrowRectInSrcImg, arrowsFullSize);
            arrowTopicDownRed = ImageReader.GetSubTexture(redArrowsTexture, downArrowRectInSrcImg, arrowsFullSize);

            // Cut out green up/down arrows (topic)
            Texture2D greenArrowsTexture = ImageReader.GetTexture(greenArrowsTextureName);
            arrowTopicUpGreen = ImageReader.GetSubTexture(greenArrowsTexture, upArrowRectInSrcImg, arrowsFullSize);
            arrowTopicDownGreen = ImageReader.GetSubTexture(greenArrowsTexture, downArrowRectInSrcImg, arrowsFullSize);

            Color32[] colors;
            Color32[] rotated;
            colors = arrowTopicDownRed.GetPixels32();
            rotated = ImageProcessing.RotateColors(ref colors, arrowTopicUpRed.height, arrowTopicUpRed.width);
            arrowTopicLeftRed = new Texture2D(arrowTopicUpRed.height, arrowTopicUpRed.width, TextureFormat.ARGB32, false);
            arrowTopicLeftRed.SetPixels32(ImageProcessing.FlipHorizontallyColors(ref rotated, arrowTopicLeftRed.width, arrowTopicLeftRed.height), 0);
            arrowTopicLeftRed.Apply(false);
            arrowTopicLeftRed.filterMode = DaggerfallUI.Instance.GlobalFilterMode;

            colors = arrowTopicUpRed.GetPixels32();
            rotated = ImageProcessing.RotateColors(ref colors, arrowTopicDownRed.height, arrowTopicDownRed.width);
            arrowTopicRightRed = new Texture2D(arrowTopicUpRed.height, arrowTopicUpRed.width, TextureFormat.ARGB32, false);
            arrowTopicRightRed.SetPixels32(ImageProcessing.FlipHorizontallyColors(ref rotated, arrowTopicRightRed.width, arrowTopicRightRed.height));
            arrowTopicRightRed.Apply(false);
            arrowTopicRightRed.filterMode = DaggerfallUI.Instance.GlobalFilterMode;

            colors = arrowTopicDownGreen.GetPixels32();
            rotated = ImageProcessing.RotateColors(ref colors, arrowTopicUpGreen.height, arrowTopicUpGreen.width);
            arrowTopicLeftGreen = new Texture2D(arrowTopicUpGreen.height, arrowTopicUpGreen.width, TextureFormat.ARGB32, false);
            arrowTopicLeftGreen.SetPixels32(ImageProcessing.FlipHorizontallyColors(ref rotated, arrowTopicLeftGreen.width, arrowTopicLeftGreen.height));
            arrowTopicLeftGreen.Apply(false);
            arrowTopicLeftGreen.filterMode = DaggerfallUI.Instance.GlobalFilterMode;

            colors = arrowTopicUpGreen.GetPixels32();
            rotated = ImageProcessing.RotateColors(ref colors, arrowTopicDownGreen.height, arrowTopicDownGreen.width);
            arrowTopicRightGreen = new Texture2D(arrowTopicDownGreen.height, arrowTopicDownGreen.width, TextureFormat.ARGB32, false);
            arrowTopicRightGreen.SetPixels32(ImageProcessing.FlipHorizontallyColors(ref rotated, arrowTopicRightGreen.width, arrowTopicRightGreen.height));
            arrowTopicRightGreen.Apply(false);
            arrowTopicRightGreen.filterMode = DaggerfallUI.Instance.GlobalFilterMode;

            // Cut out red up/down arrows (conversation)           
            arrowConversationUpRed = ImageReader.GetSubTexture(redArrowsTexture, upArrowRectInSrcImg, arrowsFullSize);
            arrowConversationDownRed = ImageReader.GetSubTexture(redArrowsTexture, downArrowRectInSrcImg, arrowsFullSize);

            // Cut out green up/down arrows (conversation)
            arrowConversationUpGreen = ImageReader.GetSubTexture(greenArrowsTexture, upArrowRectInSrcImg, arrowsFullSize);
            arrowConversationDownGreen = ImageReader.GetSubTexture(greenArrowsTexture, downArrowRectInSrcImg, arrowsFullSize);

            listboxConversation = new ListBox();
            listboxConversation.OnScroll += ListBoxConversation_OnScroll;
            listboxConversation.OnUseSelectedItem += ListboxConversation_OnUseSelectedItem;
            listboxConversation.Position = new Vector2(189, 65);
            listboxConversation.Size = new Vector2(114, 126);
            listboxConversation.RowSpacing = 4;
            listboxConversation.MaxCharacters = -1; // text is wrapped, so no max characters defined
            listboxConversation.Name = "list_answers";
            listboxConversation.WrapTextItems = true;
            listboxConversation.WrapWords = true;
            listboxConversation.RectRestrictedRenderArea = new Rect(listboxConversation.Position, listboxConversation.Size);
            listboxConversation.RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.ParentCoordinates;
            listboxConversation.VerticalScrollMode = ListBox.VerticalScrollModes.PixelWise;
            listboxConversation.SelectedShadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;
            mainPanel.Components.Add(listboxConversation);

            SetStartConversation();

            SetupButtons();
            SetupCheckboxes();
            SetupScrollBars();
            SetupScrollButtons();                                   

            SetTalkModeWhereIs();

            //UpdateButtonState();
            UpdateCheckboxes();
            UpdateScrollBarsTopic();
            UpdateScrollButtonsTopic();
            UpdateScrollBarConversation();
            UpdateScrollButtonsConversation();

            isSetup = true;
        }

        void SetStartConversation()
        {
            ClearConversationFollowUps(removeFromListbox: false);
            gamepadFocusConversationFollowUps = false;

            if (listboxConversation != null)
            {
                listboxConversation.ClearItems();

                ListBox.ListItem textLabelNPCGreeting;
                listboxConversation.AddItem(NormalizeTalkMessage(TalkManager.Instance.NPCGreetingText), out textLabelNPCGreeting);
                textLabelNPCGreeting.selectedTextColor = textcolorHighlighted;
                textLabelNPCGreeting.textLabel.HorizontalAlignment = HorizontalAlignment.Left;
                textLabelNPCGreeting.textLabel.HorizontalTextAlignment = TextLabel.HorizontalTextAlignmentSetting.Left;
                if (DaggerfallUnity.Settings.EnableModernConversationStyleInTalkWindow)
                {
                    textLabelNPCGreeting.textLabel.TextScale = textScaleModernConversationStyle;
                    textLabelNPCGreeting.textLabel.MaxWidth = (int)(textLabelNPCGreeting.textLabel.MaxWidth * textBlockSizeModernConversationStyle);
                    textLabelNPCGreeting.textLabel.BackgroundColor = textcolorAnswerBackgroundModernConversationStyle;
                    textLabelNPCGreeting.textLabel.VerticalPadding = conversationBubbleVerticalPadding;
                }
            }

            TalkManager.Instance.StartNewConversation();
        }

        protected virtual void SetupButtons()
        {
            buttonTellMeAbout = new Button();
            buttonTellMeAbout.Position = new Vector2(4, 4);
            buttonTellMeAbout.Size = new Vector2(107, 10);
            buttonTellMeAbout.Name = "button_tellmeabout";
            buttonTellMeAbout.OnMouseClick += ButtonTellMeAbout_OnMouseClick;
            buttonTellMeAbout.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkTellMeAbout);
            mainPanel.Components.Add(buttonTellMeAbout);

            buttonWhereIs = new Button();
            buttonWhereIs.Position = new Vector2(4, 14);
            buttonWhereIs.Size = new Vector2(107, 10);
            buttonWhereIs.Name = "button_whereis";
            buttonWhereIs.OnMouseClick += ButtonWhereIs_OnMouseClick;
            buttonWhereIs.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkWhereIs);
            mainPanel.Components.Add(buttonWhereIs);

            buttonCategoryLocation = new Button();
            buttonCategoryLocation.Position = new Vector2(4, 26);
            buttonCategoryLocation.Size = new Vector2(107, 10);
            buttonCategoryLocation.Name = "button_categoryLocation";
            buttonCategoryLocation.OnMouseClick += ButtonCategoryLocation_OnMouseClick;
            buttonCategoryLocation.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkCategoryLocation);
            mainPanel.Components.Add(buttonCategoryLocation);

            buttonCategoryPerson = new Button();
            buttonCategoryPerson.Position = new Vector2(4, 36);
            buttonCategoryPerson.Size = new Vector2(107, 10);
            buttonCategoryPerson.Name = "button_categoryPeople";
            buttonCategoryPerson.OnMouseClick += ButtonCategoryPeople_OnMouseClick;
            buttonCategoryPerson.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkCategoryPeople);
            mainPanel.Components.Add(buttonCategoryPerson);

            buttonCategoryThings = new Button();
            buttonCategoryThings.Position = new Vector2(4, 46);
            buttonCategoryThings.Size = new Vector2(107, 10);
            buttonCategoryThings.Name = "button_categoryThings";
            buttonCategoryThings.OnMouseClick += ButtonCategoryThings_OnMouseClick;
            buttonCategoryThings.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkCategoryThings);
            mainPanel.Components.Add(buttonCategoryThings);

            buttonCategoryWork = new Button();
            buttonCategoryWork.Position = new Vector2(4, 56);
            buttonCategoryWork.Size = new Vector2(107, 10);
            buttonCategoryWork.Name = "button_categoryWork";
            buttonCategoryWork.OnMouseClick += ButtonCategoryWork_OnMouseClick;
            buttonCategoryWork.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkCategoryWork);
            mainPanel.Components.Add(buttonCategoryWork);

            buttonOkay = new Button();
            buttonOkay.Position = new Vector2(4, 186);
            buttonOkay.Size = new Vector2(107, 10);
            buttonOkay.Name = "button_okay";
            buttonOkay.OnMouseClick += ButtonOkay_OnMouseClick;
            buttonOkay.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkAsk);
            mainPanel.Components.Add(buttonOkay);

            buttonGoodbye = new Button();
            buttonGoodbye.Position = new Vector2(118, 183);
            buttonGoodbye.Size = new Vector2(67, 10);
            buttonGoodbye.Name = "button_goodbye";
            buttonGoodbye.OnMouseClick += ButtonGoodbye_OnMouseClick;
            buttonGoodbye.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkExit);
            buttonGoodbye.OnKeyboardEvent += ButtonGoodbye_OnKeyboardEvent;

            mainPanel.Components.Add(buttonGoodbye);

            buttonLogbook = new Button {
                Position = new Vector2(118, 158),
                Size = new Vector2(67, 18),
                ToolTip = defaultToolTip,
                ToolTipText = TextManager.Instance.GetLocalizedText("copyLogbookInfo"),
            };
            if (defaultToolTip != null)
                buttonLogbook.ToolTip.ToolTipDelay = 1;
            buttonLogbook.OnMouseClick += ButtonLogbook_OnMouseClick;
            buttonLogbook.OnRightMouseClick += ButtonLogbook_OnRightMouseClick;
            // Can only assign one hotkey :(
            buttonLogbook.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkCopy);
            mainPanel.Components.Add(buttonLogbook);
        }

        protected virtual void SetupCheckboxes()
        {
            buttonCheckboxTonePolite = DaggerfallUI.AddButton(rectButtonTonePolite, NativePanel);
            buttonCheckboxTonePolite.OnMouseClick += ButtonTonePolite_OnClickHandler;
            buttonCheckboxTonePolite.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkTonePolite);
            buttonCheckboxToneNormal = DaggerfallUI.AddButton(rectButtonToneNormal, NativePanel);
            buttonCheckboxToneNormal.OnMouseClick += ButtonToneNormal_OnClickHandler;
            buttonCheckboxToneNormal.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkToneNormal);
            buttonCheckboxToneBlunt = DaggerfallUI.AddButton(rectButtonToneBlunt, NativePanel);
            buttonCheckboxToneBlunt.OnMouseClick += ButtonToneBlunt_OnClickHandler;
            buttonCheckboxToneBlunt.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.TalkToneBlunt);

            panelTone = DaggerfallUI.AddPanel(new Rect(panelTonePolitePos, panelToneSize), NativePanel);
            panelTone.BackgroundColor = toggleColor;
        }

        protected virtual void SetupScrollBars()
        {
            // topic list scroll bar (e.g. items in character inventory)
            verticalScrollBarTopic = new VerticalScrollBar();
            verticalScrollBarTopic.Position = new Vector2(104, 87);
            verticalScrollBarTopic.Size = new Vector2(5, 73);
            verticalScrollBarTopic.OnScroll += VerticalScrollBarTopic_OnScroll;
            NativePanel.Components.Add(verticalScrollBarTopic);

            horizontalSliderTopic = new HorizontalSlider();
            horizontalSliderTopic.Position = new Vector2(22, 178);
            horizontalSliderTopic.Size = new Vector2(62, 5);
            horizontalSliderTopic.OnScroll += HorizontalSliderTopic_OnScroll;
            NativePanel.Components.Add(horizontalSliderTopic);

            // conversion list scroll bar
            verticalScrollBarConversation = new VerticalScrollBar();
            verticalScrollBarConversation.Position = new Vector2(305, 81);
            verticalScrollBarConversation.Size = new Vector2(5, 94);
            verticalScrollBarConversation.OnScroll += VerticalScrollBarConversation_OnScroll;
            NativePanel.Components.Add(verticalScrollBarConversation);         
        }

        protected virtual void SetupScrollButtons()
        {
            buttonTopicUp = DaggerfallUI.AddButton(rectButtonTopicUp, NativePanel);
            buttonTopicUp.BackgroundTexture = arrowTopicUpRed;
            buttonTopicUp.OnMouseClick += ButtonTopicUp_OnMouseClick;

            buttonTopicDown = DaggerfallUI.AddButton(rectButtonTopicDown, NativePanel);
            buttonTopicDown.BackgroundTexture = arrowTopicDownRed;
            buttonTopicDown.OnMouseClick += ButtonTopicDown_OnMouseClick;

            buttonTopicLeft = DaggerfallUI.AddButton(rectButtonTopicLeft, NativePanel);
            buttonTopicLeft.BackgroundTexture = arrowTopicLeftRed;
            buttonTopicLeft.OnMouseClick += ButtonTopicLeft_OnMouseClick;

            buttonTopicRight = DaggerfallUI.AddButton(rectButtonTopicRight, NativePanel);
            buttonTopicRight.BackgroundTexture = arrowTopicRightRed;
            buttonTopicRight.OnMouseClick += ButtonTopicRight_OnMouseClick;


            buttonConversationUp = DaggerfallUI.AddButton(rectButtonConversationUp, NativePanel);
            buttonConversationUp.BackgroundTexture = arrowConversationUpRed;
            buttonConversationUp.OnMouseClick += ButtonConversationUp_OnMouseClick;

            buttonConversationDown = DaggerfallUI.AddButton(rectButtonConversationDown, NativePanel);
            buttonConversationDown.BackgroundTexture = arrowConversationDownRed;
            buttonConversationDown.OnMouseClick += ButtonConversationDown_OnMouseClick;
        }

        protected virtual void UpdateScrollBarsTopic()
        {
            verticalScrollBarTopic.DisplayUnits = (int)listboxTopic.Size.y; //Math.Min(maxNumTopicsShown, listboxTopic.Count);
            verticalScrollBarTopic.TotalUnits = listboxTopic.HeightContent();  //listboxTopic.Count;
            verticalScrollBarTopic.ScrollIndex = 0;
            verticalScrollBarTopic.Update();

            horizontalSliderTopic.DisplayUnits = (int)listboxTopic.Size.x; //maxNumCharactersOfTopicShown;
            horizontalSliderTopic.TotalUnits = listboxTopic.WidthContent();  //lengthOfLongestItemInListBox;
            horizontalSliderTopic.ScrollIndex = 0;
            horizontalSliderTopic.Update();
        }

        protected virtual void UpdateScrollBarConversation()
        {
            verticalScrollBarConversation.DisplayUnits = (int)listboxConversation.Size.y; //Math.Max(5, listboxConversation.HeightContent() / 10);
            verticalScrollBarConversation.TotalUnits = listboxConversation.HeightContent();
            verticalScrollBarConversation.ScrollIndex = 0;
            if (listboxConversation.Count > 0)
                verticalScrollBarConversation.ScrollIndex = listboxConversation.HeightContent() - (int)listboxConversation.Size.y; //listboxConversation.GetItem(listboxConversation.Count - 1).textLabel.TextHeight;
            verticalScrollBarConversation.Update();
        }

        protected virtual void UpdateScrollButtonsTopic()
        {
            int verticalScrollIndex = GetSafeScrollIndex(verticalScrollBarTopic);
            // Update scroller buttons
            UpdateListTopicScrollerButtons(verticalScrollBarTopic, verticalScrollIndex, listboxTopic.HeightContent(), buttonTopicUp, buttonTopicDown);
            buttonTopicUp.Update();
            buttonTopicDown.Update();

            int horizontalScrollIndex = GetSafeScrollIndex(horizontalSliderTopic);
            // Update scroller buttons
            UpdateListTopicScrollerButtonsLeftRight(horizontalSliderTopic, horizontalScrollIndex, widthOfLongestItemInListBox, buttonTopicLeft, buttonTopicRight);
            buttonTopicLeft.Update();
            buttonTopicRight.Update();
        }

        protected virtual void UpdateScrollButtonsConversation()
        {
            int scrollIndex = GetSafeScrollIndex(verticalScrollBarConversation);
            // Update scroller buttons
            UpdateListConversationScrollerButtons(verticalScrollBarConversation, scrollIndex, listboxConversation.HeightContent(), buttonConversationUp, buttonConversationDown);
            buttonConversationUp.Update();
            buttonConversationDown.Update();
        }

        protected virtual void SetListboxTopics(ref ListBox listboxTopic, List<TalkManager.ListItem> listTopic)
        {
            // Deduplicate captions while always preserving NavigationBack ("Previous List") rows.
            // Keep listCurrentTopics index-aligned with the visual listbox.
            List<TalkManager.ListItem> filtered = new List<TalkManager.ListItem>(listTopic != null ? listTopic.Count : 0);
            HashSet<string> seenCaptions = new HashSet<string>();
            if (listTopic != null)
            {
                for (int i = 0; i < listTopic.Count; i++)
                {
                    TalkManager.ListItem item = listTopic[i];
                    if (item == null)
                        continue;
                    if (item.type == TalkManager.ListItemType.NavigationBack)
                    {
                        filtered.Add(item);
                        continue;
                    }
                    string caption = item.caption;
                    if (caption == null)
                        caption = item.key ?? String.Empty;
                    if (caption == String.Empty)
                        caption = TextManager.Instance.GetLocalizedText("resolvingError");
                    if (seenCaptions.Contains(caption))
                        continue;
                    seenCaptions.Add(caption);
                    filtered.Add(item);
                }
            }
            listCurrentTopics = filtered;
            listTopic = filtered;

            listboxTopic.ClearItems();            
            for (int i = 0; i < listTopic.Count; i++)
            {
                TalkManager.ListItem item = listTopic[i];
                ListBox.ListItem listboxItem;
                if (item.caption == null) // this is a check to detect problems arising from old save data - where caption end up as null
                {
                    item.caption = item.key; //  just try to take key as caption then (answers might still be broken)
                    if (item.caption == String.Empty)
                        item.caption = TextManager.Instance.GetLocalizedText("resolvingError");
                }
                else if (item.caption == String.Empty)
                {
                    item.caption = TextManager.Instance.GetLocalizedText("resolvingError");
                }
                listboxTopic.AddItem(item.caption, out listboxItem);
                if (item.type == TalkManager.ListItemType.NavigationBack)
                {
                    listboxItem.textColor = textcolorCaptionGotoParentList;
                    //listboxItem.selectedTextColor = textcolorCaptionGotoParentListHighlighted;
                }
            }

            // compute length of longest item in listbox from current list items...
            //lengthOfLongestItemInListBox = listboxTopic.LengthOfLongestItem();
            widthOfLongestItemInListBox = listboxTopic.WidthContent();

            // update listboxTopic.MaxHorizontalScrollIndex            
            //listboxTopic.MaxHorizontalScrollIndex = Math.Max(0, lengthOfLongestItemInListBox - maxNumCharactersOfTopicShown);
            listboxTopic.MaxHorizontalScrollIndex = Math.Max(0, widthOfLongestItemInListBox - (int)listboxTopic.Size.x);
            
            listboxTopic.Update();
            UpdateScrollBarsTopic();
            UpdateScrollButtonsTopic();

            if (listTopic.Count <= 0)
                return;

            if (listTopic[0].listParentItems != null) // first entry is "previous" item
            {
                listboxTopic.SelectIndex(1);
            }
            else
            {
                listboxTopic.SelectIndex(0);
                //listboxTopic.SelectNone();
                //UpdateQuestion(-1); // important since it might have selected question from last double-click action when changing level of topic tree
            }
        }

        protected virtual void ClearListboxTopics()
        {
            listboxTopic.ClearItems();
            //lengthOfLongestItemInListBox = 0;
            widthOfLongestItemInListBox = 0;
            listboxTopic.MaxHorizontalScrollIndex = 0;
        }

        protected virtual void UpdateCheckboxes()
        {
            //update tone selection
            switch (selectedTalkTone)
            {
                case TalkTone.Polite:
                default:
                    panelTone.Position = panelTonePolitePos;
                    break;
                case TalkTone.Normal:
                    panelTone.Position = panelToneNormalPos;
                    break;
                case TalkTone.Blunt:
                    panelTone.Position = panelToneBluntPos;
                    break;
            }

        }

        protected virtual void SetTalkModeTellMeAbout()
        {
            selectedTalkOption = TalkOption.TellMeAbout;
            if (selectedTalkOption == talkOptionLastUsed)
                return;
            talkOptionLastUsed = selectedTalkOption;

            talkCategoryLastUsed = TalkCategory.None; // important so that category is enabled again when switching back to TalkOption.WhereIs

            buttonTellMeAbout.BackgroundTexture = textureTellMeAboutHighlighted;
            buttonWhereIs.BackgroundTexture = textureWhereIsGrayedOut;
            buttonCategoryLocation.BackgroundTexture = textureCategoryLocationGrayedOut;
            buttonCategoryPerson.BackgroundTexture = textureCategoryPersonGrayedOut;
            buttonCategoryThings.BackgroundTexture = textureCategoryThingGrayedOut;
            buttonCategoryWork.BackgroundTexture = textureCategoryWorkGrayedOut;

            OrganicTalkDiscovery.EnsureFollowUpTopicsInjected();
            SetListboxTopics(ref listboxTopic, TalkManager.Instance.ListTopicTellMeAbout);
            listboxTopic.Update();

            UpdateScrollBarsTopic();
            UpdateScrollButtonsTopic();

            UpdateQuestion(listboxTopic.SelectedIndex);
        }

        protected virtual void SetTalkModeWhereIs()
        {
            selectedTalkOption = TalkOption.WhereIs;
            if (selectedTalkOption == talkOptionLastUsed)
                return;
            talkOptionLastUsed = selectedTalkOption;

            buttonTellMeAbout.BackgroundTexture = textureTellMeAboutGrayedOut;
            buttonWhereIs.BackgroundTexture = textureWhereIsHighlighted;

            SetTalkCategory(selectedTalkCategory);
        }

        protected virtual void SetTalkCategory(TalkCategory talkCategory)
        {
            switch (talkCategory)
            {
                case TalkCategory.Location:
                default:
                    SetTalkCategoryLocation();
                    break;
                case TalkCategory.People:
                    SetTalkCategoryPeople();
                    break;
                case TalkCategory.Things:
                    SetTalkCategoryThings();
                    break;
                case TalkCategory.Work:
                    SetTalkCategoryWork();
                    break;
                case TalkCategory.None:
                    SetTalkCategoryNone();
                    break;
            }
        }

        protected virtual void SetTalkCategoryNone()
        {
            ClearCurrentQuestion();

            selectedTalkCategory = TalkCategory.None;
            talkCategoryLastUsed = TalkCategory.None;

            buttonCategoryLocation.BackgroundTexture = textureCategoryLocationGrayedOut;
            buttonCategoryPerson.BackgroundTexture = textureCategoryPersonGrayedOut;
            buttonCategoryThings.BackgroundTexture = textureCategoryThingGrayedOut;
            buttonCategoryWork.BackgroundTexture = textureCategoryWorkGrayedOut;

            ClearListboxTopics();
            listboxTopic.Update();

            UpdateScrollBarsTopic();
            UpdateScrollButtonsTopic();
        }

        protected virtual void SetTalkCategoryLocation()
        {
            selectedTalkCategory = TalkCategory.Location;
            if (selectedTalkCategory == talkCategoryLastUsed)
                return;
            talkCategoryLastUsed = selectedTalkCategory;

            buttonCategoryLocation.BackgroundTexture = textureCategoryLocationHighlighted;
            buttonCategoryPerson.BackgroundTexture = textureCategoryPersonGrayedOut;
            buttonCategoryThings.BackgroundTexture = textureCategoryThingGrayedOut;
            buttonCategoryWork.BackgroundTexture = textureCategoryWorkGrayedOut;

            SetListboxTopics(ref listboxTopic, TalkManager.Instance.ListTopicLocation);
            listboxTopic.Update();

            UpdateScrollBarsTopic();
            UpdateScrollButtonsTopic();

            UpdateQuestion(listboxTopic.SelectedIndex);
        }

        protected virtual void SetTalkCategoryPeople()
        {
            selectedTalkCategory = TalkCategory.People;
            if (selectedTalkCategory == talkCategoryLastUsed)
                return;
            talkCategoryLastUsed = selectedTalkCategory;

            buttonCategoryLocation.BackgroundTexture = textureCategoryLocationGrayedOut;
            buttonCategoryPerson.BackgroundTexture = textureCategoryPersonHighlighted;
            buttonCategoryThings.BackgroundTexture = textureCategoryThingGrayedOut;
            buttonCategoryWork.BackgroundTexture = textureCategoryWorkGrayedOut;

            SetListboxTopics(ref listboxTopic, TalkManager.Instance.ListTopicPerson);
            listboxTopic.Update();

            UpdateScrollBarsTopic();
            UpdateScrollButtonsTopic();

            UpdateQuestion(listboxTopic.SelectedIndex);
        }

        protected virtual void SetTalkCategoryThings()
        {
            selectedTalkCategory = TalkCategory.Things;
            if (selectedTalkCategory == talkCategoryLastUsed)
                return;
            talkCategoryLastUsed = selectedTalkCategory;

            buttonCategoryLocation.BackgroundTexture = textureCategoryLocationGrayedOut;
            buttonCategoryPerson.BackgroundTexture = textureCategoryPersonGrayedOut;
            buttonCategoryThings.BackgroundTexture = textureCategoryThingHighlighted;
            buttonCategoryWork.BackgroundTexture = textureCategoryWorkGrayedOut;

            SetListboxTopics(ref listboxTopic, TalkManager.Instance.ListTopicThings);
            listboxTopic.Update();

            UpdateScrollBarsTopic();
            UpdateScrollButtonsTopic();

            UpdateQuestion(listboxTopic.SelectedIndex);
        }

        protected virtual void SetTalkCategoryWork()
        {
            selectedTalkCategory = TalkCategory.Work;
            if (selectedTalkCategory == talkCategoryLastUsed)
                return;
            talkCategoryLastUsed = selectedTalkCategory;

            buttonCategoryLocation.BackgroundTexture = textureCategoryLocationGrayedOut;
            buttonCategoryPerson.BackgroundTexture = textureCategoryPersonGrayedOut;
            buttonCategoryThings.BackgroundTexture = textureCategoryThingGrayedOut;
            buttonCategoryWork.BackgroundTexture = textureCategoryWorkHighlighted;

            ClearListboxTopics();
            listboxTopic.Update();

            UpdateScrollBarsTopic();
            UpdateScrollButtonsTopic();

            // create fake list item so that we can call function and set its questionType to QuestionType.Work
            TalkManager.ListItem listItem = new TalkManager.ListItem();
            listItem.questionType = TalkManager.QuestionType.Work;
            currentQuestion = TalkManager.Instance.GetQuestionText(listItem, selectedTalkTone);
            textlabelPlayerSays.Text = currentQuestion;
        }

        /// <summary>
        /// Gets safe scroll index.
        /// Scroller will be adjust to always be inside display range where possible.
        /// </summary>
        protected virtual int GetSafeScrollIndex(VerticalScrollBar scroller)
        {
            // Get current scroller index
            int scrollIndex = scroller.ScrollIndex;
            if (scrollIndex < 0)
                scrollIndex = 0;

            // Ensure scroll index within current range
            if (scrollIndex + scroller.DisplayUnits > scroller.TotalUnits)
            {
                scrollIndex = scroller.TotalUnits - scroller.DisplayUnits;
                if (scrollIndex < 0) scrollIndex = 0;
                scroller.Reset(scroller.DisplayUnits, scroller.TotalUnits, scrollIndex);
            }

            return scrollIndex;
        }

        /// <summary>
        /// Gets safe scroll index.
        /// Scroller will be adjust to always be inside display range where possible.
        /// </summary>
        protected virtual int GetSafeScrollIndex(HorizontalSlider slider)
        {
            // Get current scroller index
            int sliderIndex = slider.ScrollIndex;
            if (sliderIndex < 0)
                sliderIndex = 0;

            // Ensure scroll index within current range
            if (sliderIndex + slider.DisplayUnits > slider.TotalUnits)
            {
                sliderIndex = slider.TotalUnits - slider.DisplayUnits;
                if (sliderIndex < 0) sliderIndex = 0;
                slider.Reset(slider.DisplayUnits, slider.TotalUnits, sliderIndex);
            }

            return sliderIndex;
        }

        // Updates red/green state of scroller buttons
        protected virtual void UpdateListTopicScrollerButtons(VerticalScrollBar verticalScrollBar, int index, int count, Button upButton, Button downButton)
        {
            // Update up button
            if (index > 0)
                upButton.BackgroundTexture = arrowTopicUpGreen;
            else
                upButton.BackgroundTexture = arrowTopicUpRed;

            // Update down button
            if (index < (count - verticalScrollBar.DisplayUnits))
                downButton.BackgroundTexture = arrowTopicDownGreen;
            else
                downButton.BackgroundTexture = arrowTopicDownRed;

            // No items above or below
            if (count <= verticalScrollBar.DisplayUnits)
            {
                upButton.BackgroundTexture = arrowTopicUpRed;
                downButton.BackgroundTexture = arrowTopicDownRed;
            }
        }

        // Updates red/green state of left/right scroller buttons
        protected virtual void UpdateListTopicScrollerButtonsLeftRight(HorizontalSlider horizontalSlider, int index, int count, Button leftButton, Button rightButton)
        {
            // Update up button
            if (index > 0)
                leftButton.BackgroundTexture = arrowTopicLeftGreen;
            else
                leftButton.BackgroundTexture = arrowTopicLeftRed;

            // Update down button
            if (index < (count - horizontalSlider.DisplayUnits))
                rightButton.BackgroundTexture = arrowTopicRightGreen;
            else
                rightButton.BackgroundTexture = arrowTopicRightRed;

            // No items above or below
            if (count <= horizontalSlider.DisplayUnits)
            {
                leftButton.BackgroundTexture = arrowTopicLeftRed;
                rightButton.BackgroundTexture = arrowTopicRightRed;
            }
        }

        // Updates red/green state of scroller buttons
        protected virtual void UpdateListConversationScrollerButtons(VerticalScrollBar verticalScrollBar, int index, int count, Button upButton, Button downButton)
        {
            // Update up button
            if (index > 0)
                upButton.BackgroundTexture = arrowConversationUpGreen;
            else
                upButton.BackgroundTexture = arrowConversationUpRed;

            // Update down button
            if (index < (count - verticalScrollBar.DisplayUnits))
                downButton.BackgroundTexture = arrowConversationDownGreen;
            else
                downButton.BackgroundTexture = arrowConversationDownRed;

            // No items above or below
            if (count <= verticalScrollBar.DisplayUnits)
            {
                upButton.BackgroundTexture = arrowConversationUpRed;
                downButton.BackgroundTexture = arrowConversationDownRed;
            }
        }

        protected void ClearCurrentQuestion()
        {
            currentQuestion = "";
            textlabelPlayerSays.Text = "";
        }

        protected virtual void UpdateQuestion(int index)
        {
            TalkManager.ListItem listItem;
            if (selectedTalkOption == TalkOption.WhereIs && selectedTalkCategory == TalkCategory.Work)
            {
                listItem = new TalkManager.ListItem();
                listItem.questionType = TalkManager.QuestionType.Work;
            }
            else
            {
                if (index < 0 || index >= listboxTopic.Count)
                {
                    textlabelPlayerSays.Text = "";
                    return;
                }
                else
                {
                    listItem = listCurrentTopics[index];
                }
            }

            if (listItem.type == TalkManager.ListItemType.Item)
                currentQuestion = TalkManager.Instance.GetQuestionText(listItem, selectedTalkTone);
            else
                currentQuestion = "";

            textlabelPlayerSays.Text = currentQuestion;
        }

        protected virtual void SetQuestionAnswerPairInConversationListbox(string question, string answer)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            ListBox.ListItem textLabelQuestion;
            ListBox.ListItem textLabelAnswer;
            listboxConversation.AddItem(NormalizeTalkMessage(question), out textLabelQuestion);
            textLabelQuestion.textColor = DaggerfallUI.DaggerfallQuestionTextColor;
            textLabelQuestion.selectedTextColor = textcolorHighlighted; // textcolorQuestionHighlighted            
            textLabelQuestion.textLabel.HorizontalAlignment = HorizontalAlignment.Right;
            textLabelQuestion.textLabel.HorizontalTextAlignment = TextLabel.HorizontalTextAlignmentSetting.Left;
            //textLabelQuestion.textLabel.BackgroundColor = new Color(0.3f, 0.4f, 0.9f);
            if (DaggerfallUnity.Settings.EnableModernConversationStyleInTalkWindow)
            {
                textLabelQuestion.textLabel.TextScale = textScaleModernConversationStyle;
                textLabelQuestion.textLabel.MaxWidth = (int)(textLabelQuestion.textLabel.MaxWidth * textBlockSizeModernConversationStyle);
                textLabelQuestion.textLabel.BackgroundColor = textcolorQuestionBackgroundModernConversationStyle;
                textLabelQuestion.textLabel.VerticalPadding = conversationBubbleVerticalPadding;
            }
            listboxConversation.AddItem(NormalizeTalkMessage(answer), out textLabelAnswer);
            textLabelAnswer.selectedTextColor = textcolorHighlighted;            
            textLabelAnswer.textLabel.HorizontalAlignment = HorizontalAlignment.Left;
            textLabelAnswer.textLabel.HorizontalTextAlignment = TextLabel.HorizontalTextAlignmentSetting.Left;
            //textLabelAnswer.textLabel.BackgroundColor = new Color(0.4f, 0.3f, 0.9f);
            if (DaggerfallUnity.Settings.EnableModernConversationStyleInTalkWindow)
            {
                textLabelAnswer.textLabel.TextScale = textScaleModernConversationStyle;
                textLabelAnswer.textLabel.MaxWidth = (int)(textLabelAnswer.textLabel.MaxWidth * textBlockSizeModernConversationStyle);
                textLabelAnswer.textLabel.BackgroundColor = textcolorAnswerBackgroundModernConversationStyle;
                textLabelAnswer.textLabel.VerticalPadding = conversationBubbleVerticalPadding;
            }

            listboxConversation.SelectedIndex = listboxConversation.Count - 1; // always highlight the new answer

            UpdateScrollBarConversation();
            UpdateScrollButtonsConversation();
        }

        /// <summary>
        /// Talk TextLabels treat newlines as ordinary glyphs / strip them into run-ons.
        /// Normalize to single-line ASCII-safe whitespace so bubbles never mash topics or clip.
        /// </summary>
        static string NormalizeTalkMessage(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            System.Text.StringBuilder sb = new System.Text.StringBuilder(text.Length);
            bool pendingSpace = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n' || c == '\t')
                {
                    pendingSpace = true;
                    continue;
                }
                if (c == ' ')
                {
                    pendingSpace = true;
                    continue;
                }
                // DaggerfallFont renders non-ASCII as '?'; keep letters/punctuation ASCII-only.
                if (c > 127)
                {
                    pendingSpace = true;
                    continue;
                }
                if (pendingSpace && sb.Length > 0)
                    sb.Append(' ');
                pendingSpace = false;
                sb.Append(c);
            }
            return sb.ToString();
        }

        protected virtual void SelectTopicFromTopicList(int index, bool forceExecution = false)
        {
            // guard execution - this is important because I encountered a issue with listbox and double-click:
            // when changing listbox content and updating the listbox in the double click event callback the
            // corresponding item (at the screen position) of the newly created and set content will receive
            // the same double-click event and thus trigger its callback - which is (a) unwanted and (b) can lead -
            // in the case where the click position is a group item in first list and a "previous list" item
            // in linked second list - to an infinite loop (e.g. location list with group item on first position and
            // "previous" item on linked second list)
            // SIDE NOTE: don't use return inside this function (or if you do, don't forget to set
            // inListboxTopicContentUpdate to false again before!)
            if (inListboxTopicContentUpdate && !forceExecution)
                return;
            inListboxTopicContentUpdate = true;

            if (index < 0 || index >= listboxTopic.Count)
            {
                inListboxTopicContentUpdate = false;
                return;
            }

            listboxTopic.SelectedIndex = index;
            TalkManager.ListItem listItem = listCurrentTopics[index];
            if (listItem.type == TalkManager.ListItemType.NavigationBack)
            {
                if (listItem.listParentItems != null)
                {
                    selectionIndexLastUsed = -1;
                    SetListboxTopics(ref listboxTopic, listItem.listParentItems);
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
            }
            else if (listItem.type == TalkManager.ListItemType.ItemGroup)
            {
                if (listItem.listChildItems != null)
                {
                    selectionIndexLastUsed = -1;
                    SetListboxTopics(ref listboxTopic, listItem.listChildItems);
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
            }
            else if (listItem.type == TalkManager.ListItemType.Item)
            {
                string answer;
                bool customHandled = OrganicTalkDiscovery.TryHandleCustomTopic(listItem, out answer);
                if (!customHandled)
                {
                    answer = TalkManager.Instance.GetAnswerText(listItem);
                    if (DynamicQuestDirector.Instance != null)
                        DynamicQuestDirector.Instance.NotifyNpcTalkAnswered();
                    answer = OrganicTalkDiscovery.MaybeWeaveRumor(listItem, answer);
                }

                SetQuestionAnswerPairInConversationListbox(currentQuestion, answer);

                if (customHandled || OrganicTalkDiscovery.HasPendingFollowUp)
                {
                    UpdateListboxTopic();
                    RefreshConversationFollowUps(focusFollowUps: true);
                }
                else
                {
                    ClearConversationFollowUps(removeFromListbox: true);
                }

                UpdateQuestion(listboxTopic.SelectedIndex); // and get new question text for textlabel
            }
            inListboxTopicContentUpdate = false;
        }

        protected virtual void ListboxConversation_OnUseSelectedItem()
        {
            if (listboxConversation == null)
                return;
            int idx = listboxConversation.SelectedIndex;
            if (TryGetFollowUpTopicAtConversationIndex(idx, out TalkManager.ListItem followUp))
                AskConversationFollowUp(followUp);
        }

        #region event handlers

        protected virtual void VerticalScrollBarTopic_OnScroll()
        {
            // Update scroller
            verticalScrollBarTopic.TotalUnits = listboxTopic.HeightContent(); //listboxTopic.Count;
            int scrollIndex = GetSafeScrollIndex(verticalScrollBarTopic);

            // Update scroller buttons
            //UpdateListScrollerButtons(verticalScrollBarTopic, scrollIndex, listboxTopic.Count, buttonTopicUp, buttonTopicDown);
            UpdateListTopicScrollerButtons(verticalScrollBarTopic, scrollIndex, listboxTopic.HeightContent(), buttonTopicUp, buttonTopicDown);

            listboxTopic.ScrollIndex = scrollIndex;
            listboxTopic.Update();
        }

        protected virtual void HorizontalSliderTopic_OnScroll()
        {
            // Update scroller
            horizontalSliderTopic.TotalUnits = widthOfLongestItemInListBox; //lengthOfLongestItemInListBox;
            int horizontalScrollIndex = GetSafeScrollIndex(horizontalSliderTopic); // horizontalSliderTopicWindow.ScrollIndex;

            // Update scroller buttons
            //UpdateListScrollerButtonsLeftRight(horizontalScrollIndex, lengthOfLongestItemInListBox, buttonTopicLeft, buttonTopicRight);
            UpdateListTopicScrollerButtonsLeftRight(horizontalSliderTopic, horizontalScrollIndex, widthOfLongestItemInListBox, buttonTopicLeft, buttonTopicRight);

            listboxTopic.HorizontalScrollIndex = horizontalScrollIndex;
            listboxTopic.Update();
        }

        protected virtual void VerticalScrollBarConversation_OnScroll()
        {
            // Update scroller
            verticalScrollBarConversation.TotalUnits = listboxConversation.HeightContent();
            int scrollIndex = GetSafeScrollIndex(verticalScrollBarConversation);
            
            // Update scroller buttons
            UpdateListConversationScrollerButtons(verticalScrollBarConversation, scrollIndex, listboxConversation.HeightContent(), buttonConversationUp, buttonConversationDown);

            listboxConversation.ScrollIndex = scrollIndex;
            listboxConversation.Update();
        }

        protected virtual void ListboxTopic_OnSelectItem()
        {
            int index = listboxTopic.SelectedIndex;
            if (index != selectionIndexLastUsed)
            UpdateQuestion(index);
            selectionIndexLastUsed = index;
        }

        protected virtual void ListboxTopic_OnUseSelectedItem()
        {
            SelectTopicFromTopicList(listboxTopic.SelectedIndex);
        }

        protected virtual void ListBoxTopic_OnScroll()
        {
            int scrollIndex = listboxTopic.ScrollIndex;

            // Update scroller
            verticalScrollBarTopic.SetScrollIndexWithoutRaisingScrollEvent(scrollIndex); // important to use this function here to prevent creating infinite callback loop
            verticalScrollBarTopic.Update();

            // Update scroller buttons
            UpdateListTopicScrollerButtons(verticalScrollBarTopic, scrollIndex, listboxTopic.HeightContent(), buttonTopicUp, buttonTopicDown);
        }

        protected virtual void ListBoxConversation_OnScroll()
        {
            int scrollIndex = listboxConversation.ScrollIndex;

            // Update scroller
            verticalScrollBarConversation.SetScrollIndexWithoutRaisingScrollEvent(scrollIndex); // important to use this function here to prevent creating infinite callback loop
            verticalScrollBarConversation.Update();

            // Update scroller buttons
            UpdateListConversationScrollerButtons(verticalScrollBarConversation, scrollIndex, listboxConversation.HeightContent(), buttonConversationUp, buttonConversationDown);
        }

        protected virtual void ButtonTopicUp_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            verticalScrollBarTopic.ScrollIndex -=5;
        }

        protected virtual void ButtonTopicDown_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            verticalScrollBarTopic.ScrollIndex +=5;
        }

        protected virtual void ButtonTopicLeft_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            horizontalSliderTopic.ScrollIndex--;
        }

        protected virtual void ButtonTopicRight_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            horizontalSliderTopic.ScrollIndex++;
        }

        protected virtual void ButtonConversationUp_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            verticalScrollBarConversation.ScrollIndex -= 5;
        }

        protected virtual void ButtonConversationDown_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            verticalScrollBarConversation.ScrollIndex += 5;
        }

        protected virtual void ButtonTellMeAbout_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            SetTalkModeTellMeAbout();
        }

        protected virtual void ButtonWhereIs_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            SetTalkModeWhereIs();
        }

        protected virtual void ButtonCategoryLocation_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (selectedTalkOption == TalkOption.WhereIs)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                SetTalkCategoryLocation();
            }
        }

        protected virtual void ButtonCategoryPeople_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (selectedTalkOption == TalkOption.WhereIs)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                SetTalkCategoryPeople();
            }
        }

        protected virtual void ButtonCategoryThings_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (selectedTalkOption == TalkOption.WhereIs)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                SetTalkCategoryThings();
            }
        }

        protected virtual void ButtonCategoryWork_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (selectedTalkOption == TalkOption.WhereIs)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                SetTalkCategoryWork();
            }
        }

        protected virtual void ButtonTonePolite_OnClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            selectedTalkTone = TalkTone.Polite;
            if (TalkToneToIndex(selectedTalkTone) == toneLastUsed)
                return;
            toneLastUsed = TalkToneToIndex(selectedTalkTone);
            UpdateCheckboxes();
            UpdateQuestion(listboxTopic.SelectedIndex);
        }

        protected virtual void ButtonToneNormal_OnClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            selectedTalkTone = TalkTone.Normal;
            if (TalkToneToIndex(selectedTalkTone) == toneLastUsed)
                return;
            toneLastUsed = TalkToneToIndex(selectedTalkTone);
            UpdateCheckboxes();
            UpdateQuestion(listboxTopic.SelectedIndex);
        }

        protected virtual void ButtonToneBlunt_OnClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            selectedTalkTone = TalkTone.Blunt;
            if (TalkToneToIndex(selectedTalkTone) == toneLastUsed)
                return;
            toneLastUsed = TalkToneToIndex(selectedTalkTone);
            UpdateCheckboxes();
            UpdateQuestion(listboxTopic.SelectedIndex);
        }

        protected virtual void ButtonOkay_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (selectedTalkOption == TalkOption.WhereIs && selectedTalkCategory == TalkCategory.Work)
            {
                // create fake list item so that we can call function and set its questionType to QuestionType.Work
                TalkManager.ListItem listItem = new TalkManager.ListItem();
                listItem.questionType = TalkManager.QuestionType.Work;
                string answer = TalkManager.Instance.GetAnswerText(listItem);
                if (DynamicQuestDirector.Instance != null)
                    DynamicQuestDirector.Instance.NotifyNpcTalkAnswered();
                answer = OrganicTalkDiscovery.MaybeWeaveRumor(listItem, answer);

                SetQuestionAnswerPairInConversationListbox(currentQuestion, answer);
                if (OrganicTalkDiscovery.HasPendingFollowUp)
                {
                    // Surface the follow-up under Tell Me About so the player can pursue it.
                    selectedTalkOption = TalkOption.TellMeAbout;
                    SetTalkModeTellMeAbout();
                    RefreshConversationFollowUps(focusFollowUps: true);
                }
                else
                {
                    ClearConversationFollowUps(removeFromListbox: true);
                }
            }
            else
            {
                SelectTopicFromTopicList(listboxTopic.SelectedIndex);
            }
        }

        protected virtual void ButtonLogbook_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            GamepadCopySelectedToLogbook();
        }

        protected virtual void ButtonLogbook_OnRightMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            copyIndexes.Clear();
            for (int idx = 0; idx < listboxConversation.Count; idx++)
            {
                copyIndexes.Add(idx);
                MarkCopiedListItem(listboxConversation.GetItem(idx));
            }
        }

        protected virtual void MarkCopiedListItem(ListBox.ListItem item, bool unmark = false)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            if (unmark)
            {
                item.shadowColor = DaggerfallUI.DaggerfallDefaultShadowColor;
                item.selectedShadowColor = DaggerfallUI.DaggerfallDefaultShadowColor;
            }
            else
            {
                item.shadowColor = Color.blue;
                item.selectedShadowColor = Color.blue;
            }
        }

        protected virtual void ButtonGoodbye_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CloseWindow();
        }

        protected virtual void ButtonGoodbye_OnKeyboardEvent(BaseScreenComponent sender, Event keyboardEvent)
        {
            if (keyboardEvent.type == EventType.KeyDown)
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                isCloseWindowDeferred = true;
            }
            else if (keyboardEvent.type == EventType.KeyUp && isCloseWindowDeferred)
            {
                isCloseWindowDeferred = false;
                CloseWindow();
            }
        }

        #endregion

        #region Conversation follow-ups

        void ClearConversationFollowUps(bool removeFromListbox)
        {
            if (removeFromListbox && listboxConversation != null && conversationFollowUpIndexes.Count > 0)
            {
                // Remove from highest index first so earlier indexes stay valid.
                List<int> sorted = new List<int>(conversationFollowUpIndexes);
                sorted.Sort();
                for (int i = sorted.Count - 1; i >= 0; i--)
                {
                    int idx = sorted[i];
                    if (idx >= 0 && idx < listboxConversation.Count)
                        listboxConversation.RemoveItem(idx);
                    // Keep notebook copy indexes coherent if a follow-up was somehow copied.
                    if (copyIndexes != null)
                    {
                        for (int c = copyIndexes.Count - 1; c >= 0; c--)
                        {
                            if (copyIndexes[c] == idx)
                                copyIndexes.RemoveAt(c);
                            else if (copyIndexes[c] > idx)
                                copyIndexes[c]--;
                        }
                    }
                }
                UpdateScrollBarConversation();
                UpdateScrollButtonsConversation();
            }

            conversationFollowUpTopics.Clear();
            conversationFollowUpIndexes.Clear();
            conversationFollowUpCursor = -1;
            gamepadFocusConversationFollowUps = false;
        }

        void RefreshConversationFollowUps(bool focusFollowUps)
        {
            ClearConversationFollowUps(removeFromListbox: true);

            List<TalkManager.ListItem> followUps = OrganicTalkDiscovery.GetActiveFollowUpTopics();
            if (followUps == null || followUps.Count == 0 || listboxConversation == null)
                return;

            for (int i = 0; i < followUps.Count; i++)
            {
                TalkManager.ListItem topic = followUps[i];
                if (topic == null || string.IsNullOrEmpty(topic.caption))
                    continue;

                ListBox.ListItem row;
                listboxConversation.AddItem("> " + topic.caption, out row, -1, ConversationFollowUpTag);
                row.textColor = FollowUpTextColor;
                row.selectedTextColor = FollowUpSelectedColor;
                row.highlightedSelectedTextColor = FollowUpSelectedColor;
                if (DaggerfallUnity.Settings.EnableModernConversationStyleInTalkWindow)
                {
                    row.textLabel.TextScale = textScaleModernConversationStyle;
                    row.textLabel.MaxWidth = (int)(row.textLabel.MaxWidth * textBlockSizeModernConversationStyle);
                }

                conversationFollowUpTopics.Add(topic);
                conversationFollowUpIndexes.Add(listboxConversation.Count - 1);
            }

            if (conversationFollowUpTopics.Count == 0)
                return;

            conversationFollowUpCursor = 0;
            listboxConversation.SelectedIndex = conversationFollowUpIndexes[0];
            UpdateScrollBarConversation();
            UpdateScrollButtonsConversation();

            if (focusFollowUps)
                gamepadFocusConversationFollowUps = true;
        }

        bool TryGetFollowUpTopicAtConversationIndex(int conversationIndex, out TalkManager.ListItem topic)
        {
            topic = null;
            for (int i = 0; i < conversationFollowUpIndexes.Count; i++)
            {
                if (conversationFollowUpIndexes[i] == conversationIndex)
                {
                    topic = conversationFollowUpTopics[i];
                    return topic != null;
                }
            }
            return false;
        }

        void AskConversationFollowUp(TalkManager.ListItem listItem)
        {
            if (listItem == null || listItem.type != TalkManager.ListItemType.Item)
                return;

            // Keep HowKnowMe starter pinned and scrub any leftover follow-ups from the left list.
            OrganicTalkDiscovery.EnsureFollowUpTopicsInjected();

            currentQuestion = TalkManager.Instance.GetQuestionText(listItem, selectedTalkTone);
            textlabelPlayerSays.Text = currentQuestion;

            string answer;
            bool customHandled = OrganicTalkDiscovery.TryHandleCustomTopic(listItem, out answer);
            if (!customHandled)
            {
                answer = TalkManager.Instance.GetAnswerText(listItem);
                if (DynamicQuestDirector.Instance != null)
                    DynamicQuestDirector.Instance.NotifyNpcTalkAnswered();
                answer = OrganicTalkDiscovery.MaybeWeaveRumor(listItem, answer);
            }

            // Drop previous follow-up rows before appending the new exchange.
            ClearConversationFollowUps(removeFromListbox: true);
            SetQuestionAnswerPairInConversationListbox(currentQuestion, answer);

            if (customHandled || OrganicTalkDiscovery.HasPendingFollowUp)
            {
                selectedTalkOption = TalkOption.TellMeAbout;
                SetTalkModeTellMeAbout();
                RefreshConversationFollowUps(focusFollowUps: true);
            }

            if (listboxTopic != null)
                UpdateQuestion(listboxTopic.SelectedIndex);
        }

        void TickLogbookConfirm()
        {
            if (buttonLogbook == null || logbookConfirmUntil <= 0f)
                return;
            if (Time.unscaledTime < logbookConfirmUntil)
                return;

            logbookConfirmUntil = 0f;
            if (logbookDefaultBackgroundCached)
                buttonLogbook.BackgroundColor = logbookDefaultBackground;
        }

        #endregion

        #region Gamepad helpers

        static readonly Color GamepadTopicGold = TopicSelectedCream;
        static readonly Color GamepadTopicGoldBright = TopicSelectedCream;

        /// <summary>Topic row count for the dedicated GamepadTalkNavigator.</summary>
        public int GamepadTopicCount
        {
            get { return listboxTopic != null ? listboxTopic.Count : 0; }
        }

        /// <summary>Currently highlighted topic index (-1 if none).</summary>
        public int GamepadSelectedTopicIndex
        {
            get { return listboxTopic != null ? listboxTopic.SelectedIndex : -1; }
        }

        /// <summary>True when right-hand contextual follow-ups are available.</summary>
        public bool GamepadHasConversationFollowUps
        {
            get { return conversationFollowUpTopics.Count > 0; }
        }

        /// <summary>True when D-pad focus is on the right-hand follow-up choices.</summary>
        public bool GamepadFocusOnConversationFollowUps
        {
            get { return gamepadFocusConversationFollowUps && conversationFollowUpTopics.Count > 0; }
        }

        /// <summary>Ask / activate the highlighted topic (same path as Okay / double-click).</summary>
        public void GamepadAskSelectedTopic()
        {
            if (GamepadFocusOnConversationFollowUps)
            {
                if (conversationFollowUpCursor >= 0 && conversationFollowUpCursor < conversationFollowUpTopics.Count)
                    AskConversationFollowUp(conversationFollowUpTopics[conversationFollowUpCursor]);
                return;
            }

            ButtonOkay_OnMouseClick(null, Vector2.zero);
        }

        /// <summary>Cycle Polite → Normal → Blunt and refresh checkboxes / question text.</summary>
        public void GamepadCycleTone()
        {
            int next = (TalkToneToIndex(selectedTalkTone) + 1) % 3;
            switch (next)
            {
                case 0:
                    selectedTalkTone = TalkTone.Polite;
                    break;
                case 1:
                    selectedTalkTone = TalkTone.Normal;
                    break;
                default:
                    selectedTalkTone = TalkTone.Blunt;
                    break;
            }
            toneLastUsed = TalkToneToIndex(selectedTalkTone);
            UpdateCheckboxes();
            if (listboxTopic != null)
                UpdateQuestion(listboxTopic.SelectedIndex);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        /// <summary>
        /// 0 Tell Me About, 1 Where Is Location, 2 People, 3 Things, 4 Work.
        /// </summary>
        public void GamepadSetCategoryMode(int modeIndex)
        {
            gamepadFocusConversationFollowUps = false;
            modeIndex = ((modeIndex % 5) + 5) % 5;
            switch (modeIndex)
            {
                case 0:
                    SetTalkModeTellMeAbout();
                    break;
                case 1:
                    if (selectedTalkOption != TalkOption.WhereIs)
                        SetTalkModeWhereIs();
                    talkCategoryLastUsed = TalkCategory.None;
                    SetTalkCategoryLocation();
                    break;
                case 2:
                    if (selectedTalkOption != TalkOption.WhereIs)
                        SetTalkModeWhereIs();
                    talkCategoryLastUsed = TalkCategory.None;
                    SetTalkCategoryPeople();
                    break;
                case 3:
                    if (selectedTalkOption != TalkOption.WhereIs)
                        SetTalkModeWhereIs();
                    talkCategoryLastUsed = TalkCategory.None;
                    SetTalkCategoryThings();
                    break;
                case 4:
                    if (selectedTalkOption != TalkOption.WhereIs)
                        SetTalkModeWhereIs();
                    talkCategoryLastUsed = TalkCategory.None;
                    SetTalkCategoryWork();
                    break;
            }
            GamepadApplyGoldHighlight();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        /// <summary>Move topic or follow-up selection by delta (-1 previous, +1 next).</summary>
        public void GamepadMoveTopic(int delta)
        {
            if (GamepadFocusOnConversationFollowUps)
            {
                GamepadMoveConversationFollowUp(delta);
                return;
            }

            if (listboxTopic == null || listboxTopic.Count <= 0)
                return;

            if (listboxTopic.SelectedIndex < 0)
                listboxTopic.SelectedIndex = 0;

            GamepadApplyGoldHighlight();

            if (delta < 0)
                listboxTopic.SelectPrevious();
            else if (delta > 0)
                listboxTopic.SelectNext();
        }

        /// <summary>Switch D-pad focus between left topics and right follow-ups.</summary>
        public void GamepadSetFocusColumn(bool conversationFollowUps)
        {
            if (conversationFollowUps)
            {
                if (conversationFollowUpTopics.Count == 0)
                    return;
                gamepadFocusConversationFollowUps = true;
                if (conversationFollowUpCursor < 0)
                    conversationFollowUpCursor = 0;
                listboxConversation.SelectedIndex = conversationFollowUpIndexes[conversationFollowUpCursor];
            }
            else
            {
                gamepadFocusConversationFollowUps = false;
                GamepadApplyGoldHighlight();
            }
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        void GamepadMoveConversationFollowUp(int delta)
        {
            if (conversationFollowUpTopics.Count == 0)
                return;

            conversationFollowUpCursor = (conversationFollowUpCursor + delta + conversationFollowUpTopics.Count)
                % conversationFollowUpTopics.Count;
            listboxConversation.SelectedIndex = conversationFollowUpIndexes[conversationFollowUpCursor];
            UpdateScrollBarConversation();
            UpdateScrollButtonsConversation();
        }

        /// <summary>X shortcut: copy the current NPC response (selected conversation row) to the logbook.</summary>
        public void GamepadCopySelectedToLogbook()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            if (listboxConversation == null || listboxConversation.Count <= 0)
                return;

            // Work even when the right-hand pane is not explicitly focused — fall back to the
            // latest conversation row so X always copies a shown NPC response.
            if (listboxConversation.SelectedIndex < 0)
                listboxConversation.SelectedIndex = listboxConversation.Count - 1;
            if (listboxConversation.SelectedIndex < 0)
                return;

            // Prefer copying the latest NPC answer, not a follow-up prompt row.
            int idx = listboxConversation.SelectedIndex;
            if (TryGetFollowUpTopicAtConversationIndex(idx, out _))
            {
                for (int i = idx - 1; i >= 0; i--)
                {
                    if (!TryGetFollowUpTopicAtConversationIndex(i, out _))
                    {
                        idx = i;
                        break;
                    }
                }
            }

            if (!copyIndexes.Contains(idx))
            {
                copyIndexes.Add(idx);
                MarkCopiedListItem(listboxConversation.GetItem(idx));
            }
            else
            {
                copyIndexes.Remove(idx);
                MarkCopiedListItem(listboxConversation.GetItem(idx), true);
            }

            // Brief subtle confirmation flash on the Copy to Logbook button.
            if (buttonLogbook != null)
            {
                if (!logbookDefaultBackgroundCached)
                {
                    logbookDefaultBackground = buttonLogbook.BackgroundColor;
                    logbookDefaultBackgroundCached = true;
                }
                buttonLogbook.BackgroundColor = LogbookConfirmColor;
                logbookConfirmUntil = Time.unscaledTime + 0.35f;
            }
        }

        /// <summary>B shortcut: always close the talk window (Goodbye).</summary>
        public void GamepadGoodbye()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CloseWindow();
        }

        /// <summary>Back out of a child topic list, or close the talk window.</summary>
        public void GamepadLeaveOrBack()
        {
            // Child lists always lead with a NavigationBack row; Work mode clears the listbox
            // without resetting listCurrentTopics, so require a non-empty topic list too.
            if (listboxTopic != null && listboxTopic.Count > 0
                && listCurrentTopics != null && listCurrentTopics.Count > 0
                && listCurrentTopics[0].type == TalkManager.ListItemType.NavigationBack)
            {
                SelectTopicFromTopicList(0, true);
                GamepadApplyGoldHighlight();
                return;
            }

            GamepadGoodbye();
        }

        /// <summary>Update the ParentPanel bottom letterbox controller legend (PR #62/#65).</summary>
        public void GamepadSetHints(string text)
        {
            controllerLegendText = text ?? string.Empty;
            controllerLegendWanted = !string.IsNullOrEmpty(controllerLegendText);
            EnsureControllerLegend();
            ApplyControllerLegendLayout();
        }

        /// <summary>Force cream-white selection text + amber row highlight on the topic list.</summary>
        public void GamepadApplyGoldHighlight()
        {
            if (listboxTopic == null)
                return;

            listboxTopic.SelectedTextColor = GamepadTopicGold;
            for (int i = 0; i < listboxTopic.Count; i++)
            {
                ListBox.ListItem item = listboxTopic.GetItem(i);
                if (item == null)
                    continue;
                item.selectedTextColor = GamepadTopicGold;
                item.highlightedSelectedTextColor = GamepadTopicGoldBright;
            }

            UpdateTopicSelectionHighlight();
        }

        void EnsureControllerLegend()
        {
            if (controllerLegendAdded || ParentPanel == null)
                return;

            controllerLegendBar = new Panel
            {
                BackgroundColor = ControllerLegendBg,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Enabled = false
            };
            controllerLegendAccent = new Panel
            {
                BackgroundColor = ControllerLegendGold,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None
            };
            controllerLegendBar.Components.Add(controllerLegendAccent);
            controllerLegendLabel = new TextLabel
            {
                TextColor = ControllerLegendText,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Position = Vector2.zero
            };
            controllerLegendBar.Components.Add(controllerLegendLabel);
            ParentPanel.Components.Add(controllerLegendBar);
            controllerLegendAdded = true;
        }

        /// <summary>
        /// Full-width solid opaque legend in the bottom letterbox band (PR #62/#65 style).
        /// Only shown when hints are wanted and letterboxBelow &gt;= 18.
        /// </summary>
        void ApplyControllerLegendLayout()
        {
            if (!controllerLegendWanted)
            {
                if (controllerLegendBar != null)
                    controllerLegendBar.Enabled = false;
                return;
            }

            EnsureControllerLegend();
            if (controllerLegendBar == null || controllerLegendLabel == null || ParentPanel == null)
                return;

            float letterboxBelow = 0f;
            Rect parentR = ParentPanel.Rectangle;
            Rect nativeR = parentR;
            if (NativePanel != null)
            {
                _ = NativePanel.Rectangle;
                nativeR = NativePanel.Rectangle;
                letterboxBelow = Mathf.Max(0f, parentR.yMax - nativeR.yMax);
            }

            const float minBottomLetterbox = 18f;
            if (letterboxBelow < minBottomLetterbox)
            {
                controllerLegendBar.Enabled = false;
                return;
            }

            Vector2 nativeScale = Vector2.one;
            if (NativePanel != null)
                nativeScale = NativePanel.LocalScale;
            if (nativeScale.x < 1.05f || nativeScale.y < 1.05f)
            {
                float pw = ParentPanel.Size.x;
                float ph = ParentPanel.Size.y;
                if (pw > 1f && ph > 1f)
                {
                    float scale = pw > ph ? ph / 200f : pw / 320f;
                    if (320f * scale > pw)
                        scale = pw / 320f;
                    if (scale >= 1.05f)
                        nativeScale = new Vector2(scale, scale);
                }
            }

            float parentW = ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;

            float barY = nativeR.yMax - parentR.yMin;
            float barH = letterboxBelow;
            float sx = Mathf.Max(1f, nativeScale.x);
            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);

            controllerLegendBar.Enabled = true;
            controllerLegendBar.BackgroundColor = ControllerLegendBg;
            controllerLegendBar.HorizontalAlignment = HorizontalAlignment.None;
            controllerLegendBar.VerticalAlignment = VerticalAlignment.None;
            controllerLegendBar.Position = new Vector2(0f, barY);
            controllerLegendBar.Size = new Vector2(parentW, barH);

            if (controllerLegendAccent != null)
            {
                controllerLegendAccent.Position = new Vector2(0f, 0f);
                controllerLegendAccent.Size = new Vector2(parentW, accentH);
                controllerLegendAccent.BackgroundColor = ControllerLegendGold;
            }

            string promptText = controllerLegendText;
            float maxScaleForHeight = Mathf.Max(1.0f, ((barH - accentH) * 0.42f) / 7f);
            float textScale = Mathf.Clamp(0.62f * sx, 1.0f, Mathf.Min(4.2f, maxScaleForHeight));

            controllerLegendLabel.TextColor = ControllerLegendText;
            controllerLegendLabel.TextScale = textScale;
            controllerLegendLabel.Text = promptText;

            float maxW = Mathf.Max(8f, parentW - 24f);
            float textW = controllerLegendLabel.TextWidth > 0
                ? controllerLegendLabel.TextWidth
                : promptText.Length * 5.5f * textScale;
            if (textW > maxW && textW > 0.01f)
            {
                textScale *= maxW / textW;
                controllerLegendLabel.TextScale = textScale;
                controllerLegendLabel.Text = promptText;
            }

            controllerLegendLabel.HorizontalAlignment = HorizontalAlignment.Center;
            controllerLegendLabel.VerticalAlignment = VerticalAlignment.Middle;
            controllerLegendLabel.Position = new Vector2(0f, accentH * 0.5f);
        }

        /// <summary>
        /// Position amber selection fill + gold left accent behind the selected topic row.
        /// Hidden when empty or scrolled out of the listbox viewport.
        /// </summary>
        void UpdateTopicSelectionHighlight()
        {
            if (topicSelectionHighlight == null || topicSelectionAccent == null || listboxTopic == null)
                return;

            int selected = listboxTopic.SelectedIndex;
            if (listboxTopic.Count <= 0 || selected < 0 || selected >= listboxTopic.Count)
            {
                topicSelectionHighlight.Enabled = false;
                topicSelectionAccent.Enabled = false;
                return;
            }

            ListBox.ListItem selectedItem = listboxTopic.GetItem(selected);
            if (selectedItem == null || selectedItem.textLabel == null)
            {
                topicSelectionHighlight.Enabled = false;
                topicSelectionAccent.Enabled = false;
                return;
            }

            // PixelWise scroll: accumulate heights above selection, then subtract scroll offset.
            float y = 0f;
            for (int i = 0; i < selected; i++)
            {
                ListBox.ListItem item = listboxTopic.GetItem(i);
                if (item == null || item.textLabel == null)
                    continue;
                y += item.textLabel.TextHeight + listboxTopic.RowSpacing;
            }
            y -= listboxTopic.ScrollIndex;

            float rowH = Mathf.Max(8f, selectedItem.textLabel.TextHeight);
            // Hide when scrolled out of the listbox viewport.
            if (y + rowH <= 0f || y >= listboxTopic.Size.y)
            {
                topicSelectionHighlight.Enabled = false;
                topicSelectionAccent.Enabled = false;
                return;
            }

            // Clip highlight to visible portion of the listbox.
            float clippedY = Mathf.Max(0f, y);
            float clippedBottom = Mathf.Min(listboxTopic.Size.y, y + rowH);
            float clippedH = clippedBottom - clippedY;
            if (clippedH < 1f)
            {
                topicSelectionHighlight.Enabled = false;
                topicSelectionAccent.Enabled = false;
                return;
            }

            float listX = listboxTopic.Position.x;
            float listY = listboxTopic.Position.y;

            topicSelectionHighlight.Enabled = true;
            topicSelectionHighlight.BackgroundColor = TopicHighlightFill;
            topicSelectionHighlight.Position = new Vector2(listX, listY + clippedY);
            topicSelectionHighlight.Size = new Vector2(listboxTopic.Size.x, clippedH);

            topicSelectionAccent.Enabled = true;
            topicSelectionAccent.BackgroundColor = TopicHighlightAccent;
            topicSelectionAccent.Position = new Vector2(listX, listY + clippedY);
            topicSelectionAccent.Size = new Vector2(1f, clippedH);
        }

        /// <summary>Current talk tone for HUD feedback (Polite / Normal / Blunt).</summary>
        public string GamepadToneLabel
        {
            get { return selectedTalkTone.ToString(); }
        }

        /// <summary>Current category mode index matching GamepadSetCategoryMode.</summary>
        public int GamepadCategoryModeIndex
        {
            get
            {
                if (selectedTalkOption == TalkOption.TellMeAbout)
                    return 0;
                switch (selectedTalkCategory)
                {
                    case TalkCategory.People:
                        return 2;
                    case TalkCategory.Things:
                        return 3;
                    case TalkCategory.Work:
                        return 4;
                    case TalkCategory.Location:
                    default:
                        return 1;
                }
            }
        }

        #endregion
    }
}
