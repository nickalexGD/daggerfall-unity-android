// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Utility.AssetInjection;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Controller-first / touch-friendly book &amp; letter viewer. Reads the same LocalizedBook /
    /// BookFile data as classic DFU while presenting a dark-parchment reading card for Fold screens.
    /// </summary>
    public class ModernBookReaderOverlay : DaggerfallBookReaderWindow
    {
        // Base window has no ScreenDimColor; match ModernRestWaitOverlay.
        static readonly Color ScreenDim = new Color(0, 0, 0, 0.72f);
        static readonly Color ParchmentBg = new Color(0x18 / 255f, 0x15 / 255f, 0x12 / 255f, 0.96f);
        static readonly Color IvoryText = new Color(0xED / 255f, 0xE6 / 255f, 0xD6 / 255f, 1f);

        const int LinesPerPage = 14;
        const float PageScrollStep = 10f;

        Panel card;
        Panel bodyPanel;
        Panel promptBar;
        Button tapLeft;
        Button tapRight;
        TextLabel titleLabel;
        TextLabel authorLabel;
        TextLabel pageCounter;
        TextLabel bodyLabel;
        TextLabel promptLabel;
        Button closeBtn;

        readonly List<string> pages = new List<string>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();

        string bookTitle = string.Empty;
        string bookAuthor = string.Empty;
        int currentPage;
        float bodyScroll;
        float bodyMaxScroll;
        bool modernBuilt;

        public ModernBookReaderOverlay(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
        }

        #region Setup / Lifecycle

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDim;
            NativePanel.BackgroundColor = Color.clear;
            NativePanel.BackgroundTexture = null;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 300f : 288f;
            float height = unfolded ? 175f : 168f;

            card = new Panel
            {
                Size = new Vector2(width, height),
                BackgroundColor = ParchmentBg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle
            };
            card.Outline.Enabled = true;
            card.Outline.Color = ModernMenuStyle.Gold;
            NativePanel.Components.Add(card);

            titleLabel = ModernMenuStyle.Label(card, new Vector2(10, 5), string.Empty, ModernMenuStyle.GoldSoft, 0.8f);
            titleLabel.Size = new Vector2(width - 130, 11);
            authorLabel = ModernMenuStyle.Label(card, new Vector2(10, 16), string.Empty, ModernMenuStyle.Gold, 0.55f);
            authorLabel.Size = new Vector2(width - 62, 10);
            pageCounter = ModernMenuStyle.Label(card, new Vector2(width - 118, 5), string.Empty, ModernMenuStyle.MutedText, 0.55f);
            pageCounter.Size = new Vector2(64, 10);

            closeBtn = ModernMenuStyle.MakeButton(
                card,
                new Rect(width - 50, 3, 46, 12),
                "X Close",
                new Color(0.22f, 0.1f, 0.1f, 0.95f));
            closeBtn.Label.TextScale = 0.52f;
            closeBtn.OnMouseClick += (s, p) =>
            {
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                CloseWindow();
            };

            bodyPanel = new Panel
            {
                Position = new Vector2(12, 28),
                Size = new Vector2(width - 24, height - 48),
                BackgroundColor = Color.clear
            };
            card.Components.Add(bodyPanel);

            bodyLabel = ModernMenuStyle.Label(bodyPanel, new Vector2(0, 0), string.Empty, IvoryText, 0.68f);
            bodyLabel.WrapText = true;
            bodyLabel.WrapWords = true;
            bodyLabel.MaxWidth = (int)(width - 24);
            bodyLabel.ShadowColor = Color.clear;

            // Full-height tap zones for previous / next page
            tapLeft = DaggerfallUI.AddButton(new Rect(0, 28, width * 0.28f, height - 48), card);
            tapLeft.BackgroundColor = Color.clear;
            tapLeft.OnMouseClick += (s, p) => PrevPage();

            tapRight = DaggerfallUI.AddButton(new Rect(width * 0.72f, 28, width * 0.28f, height - 48), card);
            tapRight.BackgroundColor = Color.clear;
            tapRight.OnMouseClick += (s, p) => NextPage();

            promptBar = new Panel
            {
                Position = new Vector2(0, height - 14),
                Size = new Vector2(width, 14),
                BackgroundColor = ModernMenuStyle.PromptBg
            };
            card.Components.Add(promptBar);
            promptLabel = ModernMenuStyle.Label(promptBar, new Vector2(4, 2), string.Empty, ModernMenuStyle.MutedText, 0.55f);

            modernBuilt = true;
            RefreshPrompt();
            if (IsBookOpen && pages.Count > 0)
                ShowCurrentPage();
        }

        public override void OnPush()
        {
            if (IsSetup)
            {
                ShowCurrentPage();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.OpenBook);
            }
        }

        public override void Update()
        {
            if (!IsSetup || !modernBuilt)
            {
                base.Update();
                return;
            }

            ParentPanel.Update();
            RefreshPrompt();

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp())
                {
                    ModernMenuStyle.ConsumeBAndBack();
                    CloseWindow();
                }
                return;
            }

            HandleGamepad();
        }

        #endregion

        #region Open Book

        public override void OpenBook(int id)
        {
            OpenBook(DaggerfallUnity.Instance.ItemHelper.GetBookFileName(id));
        }

        public override void OpenBook(DaggerfallUnityItem target)
        {
            if (target == null || target.ItemGroup != ItemGroups.Books || target.IsArtifact)
                throw new Exception("Item is not a valid book for book reader UI.");

            OpenBook(DaggerfallUnity.Instance.ItemHelper.GetBookFileName(target.message));
        }

        public override void OpenBook(string filename)
        {
            pages.Clear();
            currentPage = 0;
            bodyScroll = 0;
            bookTitle = string.Empty;
            bookAuthor = string.Empty;
            IsBookOpen = false;

            if (string.IsNullOrEmpty(filename))
                return;

            LocalizedBook localizedBook = new LocalizedBook();
            if (!localizedBook.OpenBookFile(filename))
            {
                Debug.LogErrorFormat("ModernBookReaderOverlay: Failed to open '{0}'", filename);
                return;
            }

            bookTitle = localizedBook.Title ?? string.Empty;
            bookAuthor = localizedBook.Author ?? string.Empty;
            IsBookOpen = true;

            if (!TryLoadClassicPages(filename))
                SplitLocalizedContent(localizedBook.Content != null ? localizedBook.Content.ToString() : string.Empty);

            if (pages.Count == 0)
                pages.Add(string.Empty);

            if (modernBuilt)
                ShowCurrentPage();
        }

        bool TryLoadClassicPages(string filename)
        {
            BookFile bookFile = new BookFile();
            if (!BookReplacement.TryImportBook(filename, bookFile) &&
                !bookFile.OpenBook(DaggerfallUnity.Instance.Arena2Path, filename))
                return false;

            if (bookFile.PageCount <= 0)
                return false;

            if (string.IsNullOrEmpty(bookTitle))
                bookTitle = bookFile.Title;
            if (string.IsNullOrEmpty(bookAuthor))
                bookAuthor = bookFile.Author;

            for (int i = 0; i < bookFile.PageCount; i++)
            {
                TextFile.Token[] tokens = bookFile.GetPageTokens(i);
                pages.Add(TokensToPlainText(tokens));
            }
            return pages.Count > 0;
        }

        void SplitLocalizedContent(string content)
        {
            if (string.IsNullOrEmpty(content))
            {
                pages.Add(string.Empty);
                return;
            }

            // Strip simple markup leftovers from LocalizedBook conversion
            content = content
                .Replace("[/left]", string.Empty)
                .Replace("[/center]", string.Empty);

            string[] lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var buffer = new StringBuilder();
            int lineCount = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                // Drop font markup tags like [/font=N]
                if (line.StartsWith("[/font=", StringComparison.OrdinalIgnoreCase))
                    continue;

                buffer.AppendLine(line);
                lineCount++;
                if (lineCount >= LinesPerPage)
                {
                    pages.Add(buffer.ToString().TrimEnd());
                    buffer.Length = 0;
                    lineCount = 0;
                }
            }
            if (buffer.Length > 0)
                pages.Add(buffer.ToString().TrimEnd());
        }

        static string TokensToPlainText(TextFile.Token[] tokens)
        {
            if (tokens == null || tokens.Length == 0)
                return string.Empty;

            var sb = new StringBuilder();
            for (int i = 0; i < tokens.Length; i++)
            {
                switch (tokens[i].formatting)
                {
                    case TextFile.Formatting.Text:
                        sb.Append(tokens[i].text);
                        break;
                    case TextFile.Formatting.NewLine:
                        sb.Append('\n');
                        break;
                    case TextFile.Formatting.JustifyLeft:
                    case TextFile.Formatting.JustifyCenter:
                    case TextFile.Formatting.FontPrefix:
                    case TextFile.Formatting.PositionPrefix:
                    case TextFile.Formatting.SameLineOffset:
                    case TextFile.Formatting.EndOfPage:
                        break;
                    default:
                        break;
                }
            }
            return sb.ToString().TrimEnd();
        }

        #endregion

        #region Pages / Scroll

        void ShowCurrentPage()
        {
            if (!modernBuilt)
                return;

            titleLabel.Text = string.IsNullOrEmpty(bookTitle) ? "Book" : bookTitle;
            authorLabel.Text = string.IsNullOrEmpty(bookAuthor) ? string.Empty : ("by " + bookAuthor);
            pageCounter.Text = pages.Count > 0
                ? string.Format("Page {0} / {1}", currentPage + 1, pages.Count)
                : string.Empty;

            bodyScroll = 0;
            string text = (currentPage >= 0 && currentPage < pages.Count) ? pages[currentPage] : string.Empty;
            bodyLabel.Text = text;
            bodyLabel.Position = new Vector2(0, 0);

            // Approximate overflow for scroll (TextLabel.Size updates after layout)
            float estimatedLines = Mathf.Max(1f, text.Split('\n').Length);
            float estimatedHeight = estimatedLines * 10f;
            bodyMaxScroll = Mathf.Max(0f, estimatedHeight - bodyPanel.Size.y);
            RefreshPrompt();
        }

        void NextPage()
        {
            if (currentPage >= pages.Count - 1)
                return;
            currentPage++;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.PageTurn);
            ShowCurrentPage();
        }

        void PrevPage()
        {
            if (currentPage <= 0)
                return;
            currentPage--;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.PageTurn);
            ShowCurrentPage();
        }

        void ScrollBody(float amount)
        {
            if (bodyMaxScroll <= 0f)
                return;
            bodyScroll = Mathf.Clamp(bodyScroll + amount, -bodyMaxScroll, 0f);
            bodyLabel.Position = new Vector2(0, bodyScroll);
        }

        #endregion

        #region Input

        void HandleGamepad()
        {
            // LB / D-pad Left = previous, RB / D-pad Right = next
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxLB);
                PrevPage();
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxRB);
                NextPage();
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy))
            {
                if (dx < 0) PrevPage();
                else if (dx > 0) NextPage();
                else if (dy != 0) ScrollBody(-dy * PageScrollStep);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || (InputManager.Instance != null && InputManager.Instance.GetBackButtonDown()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseWindow();
            }
        }

        void RefreshPrompt()
        {
            if (promptLabel == null)
                return;
            promptLabel.Text = ModernMenuStyle.GamepadPrompt(
                "LB/< Prev  -  RB/> Next  -  ^/v Scroll  -  B Close",
                "Tap Left Prev  -  Tap Right Next  -  Close");
        }

        #endregion
    }
}
