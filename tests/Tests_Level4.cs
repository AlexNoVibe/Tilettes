using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace WinPanel.Tests
{
    public static class Tests_Level4
    {
        public static int RunAll(string filter)
        {
            int ran = 0;
            if (Runner.Group(filter, "TestMiniExplorerConsoleStateMachine", TestMiniExplorerConsoleStateMachine)) ran++;
            if (Runner.Group(filter, "TestOffscreenUiLayout", TestOffscreenUiLayout)) ran++;
            return ran;
        }

        private static void RunOnSta(Action body)
        {
            Exception caught = null;
            var t = new Thread(delegate()
            {
                try { body(); }
                catch (Exception ex) { caught = ex; }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            bool joined = t.Join(30000);
            Runner.Check("STA thread completed in time", joined, "");
            if (caught != null)
            {
                Runner.Check("STA thread threw unexpected exception", false, caught.ToString());
            }
        }

        private static object GetField(object target, string name)
        {
            FieldInfo fi = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi == null) throw new MissingFieldException(target.GetType().Name, name);
            return fi.GetValue(target);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo fi = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi == null) throw new MissingFieldException(target.GetType().Name, name);
            fi.SetValue(target, value);
        }

        private static object CallMethod(object target, string name, Type[] sig, object[] args)
        {
            MethodInfo mi = target.GetType().GetMethod(name,
                BindingFlags.Instance | BindingFlags.NonPublic, null, sig, null);
            if (mi == null) throw new MissingMethodException(target.GetType().Name, name);
            return mi.Invoke(target, args);
        }

        private static void TestMiniExplorerConsoleStateMachine()
        {
            RunOnSta(delegate()
            {
                string rootDir = Path.Combine(Runner.tempDir, "me_nav_root");
                string childDir = Path.Combine(rootDir, "child");
                string grandDir = Path.Combine(childDir, "grand");
                string siblingDir = Path.Combine(rootDir, "sibling");
                Directory.CreateDirectory(grandDir);
                Directory.CreateDirectory(siblingDir);

                Settings st = new Settings();
                string stPath = Path.Combine(Runner.tempDir, "me_state_settings.ini");
                string savedLang = Loc.Lang;
                try
                {
                    Loc.Lang = "en";
                    using (var form = new MiniExplorerForm(rootDir, st, stPath))
                    {
                        form.CreateControl();
                        form.PerformLayout();

                        // --- 1. IsEchoOfSent ---
                        Queue<string> sentEcho = (Queue<string>)GetField(form, "sentEcho");
                        sentEcho.Clear();
                        Runner.Check("Console: IsEchoOfSent empty queue false",
                            !(bool)CallMethod(form, "IsEchoOfSent", new Type[] { typeof(string) }, new object[] { @"C:\>dir" }), "");

                        sentEcho.Enqueue("dir");
                        Runner.Check("Console: IsEchoOfSent ignores missing prompt",
                            !(bool)CallMethod(form, "IsEchoOfSent", new Type[] { typeof(string) }, new object[] { "dir" }), "");
                        Runner.Check("Console: IsEchoOfSent ignores non-matching cmd",
                            !(bool)CallMethod(form, "IsEchoOfSent", new Type[] { typeof(string) }, new object[] { @"C:\>echo hi" }), "");
                        Runner.Check("Console: IsEchoOfSent keeps unmatched item queued",
                            sentEcho.Count == 1, "count=" + sentEcho.Count);
                        Runner.Check("Console: IsEchoOfSent matches prompt+cmd (case-insensitive)",
                            (bool)CallMethod(form, "IsEchoOfSent", new Type[] { typeof(string) }, new object[] { @"C:\work>DIR" }), "");
                        Runner.Check("Console: IsEchoOfSent dequeues matched item",
                            sentEcho.Count == 0, "count=" + sentEcho.Count);

                        // --- 2. Duplicate line collapsing (xN) ---
                        RichTextBox consoleOut = (RichTextBox)GetField(form, "consoleOut");
                        consoleOut.Clear();
                        CallMethod(form, "ResetFrameTracking", Type.EmptyTypes, null);
                        Type[] appendSig = new Type[] { typeof(string), typeof(Color), typeof(int) };
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "same line", Color.White, 2 });
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "same line", Color.White, 2 });
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "same line", Color.White, 2 });
                        string dupText = consoleOut.Text;
                        Runner.Check("Console: duplicate lines collapse to x3",
                            dupText.IndexOf("same line  \u00D73", StringComparison.Ordinal) >= 0,
                            "text=<" + dupText + ">");
                        int firstOcc = dupText.IndexOf("same line", StringComparison.Ordinal);
                        int secondOcc = firstOcc >= 0 ? dupText.IndexOf("same line", firstOcc + 1, StringComparison.Ordinal) : -1;
                        Runner.Check("Console: duplicate collapsed onto single line",
                            firstOcc >= 0 && secondOcc < 0,
                            "text=<" + dupText + ">");

                        // Mode 0 resets duplicate tracking and frame tracking.
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "--- banner ---", Color.Gray, 0 });
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "same line", Color.White, 2 });
                        string afterBanner = consoleOut.Text;
                        int bannerPos = afterBanner.IndexOf("--- banner ---", StringComparison.Ordinal);
                        int afterSamePos = bannerPos >= 0
                            ? afterBanner.IndexOf("same line", bannerPos + "--- banner ---".Length, StringComparison.Ordinal)
                            : -1;
                        Runner.Check("Console: mode 0 resets duplicate counter",
                            afterSamePos >= 0 &&
                            afterBanner.IndexOf("\u00D74", StringComparison.Ordinal) < 0 &&
                            afterBanner.IndexOf("\u00D72", StringComparison.Ordinal) < 0,
                            "text=<" + afterBanner + ">");

                        // --- 3. TryFrameRedraw (streaming columnar table) ---
                        consoleOut.Clear();
                        CallMethod(form, "ResetFrameTracking", Type.EmptyTypes, null);
                        SetField(form, "lastConsoleLine", null);
                        SetField(form, "lastConsoleLineDup", 0);

                        string hdr = "NAME      CPU       MEM";
                        CallMethod(form, "AppendConsole", appendSig, new object[] { hdr, Color.White, 2 });
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "web       1.0%      10MB", Color.White, 2 });
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "db        2.0%      20MB", Color.White, 2 });

                        // Second frame starts with identical columnar header -> in-place redraw.
                        CallMethod(form, "AppendConsole", appendSig, new object[] { hdr, Color.White, 2 });
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "web       9.9%      99MB", Color.White, 2 });
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "db        3.3%      33MB", Color.White, 2 });
                        string frameText = consoleOut.Text;
                        Runner.Check("Console: TryFrameRedraw shows updated rows",
                            frameText.IndexOf("9.9%", StringComparison.Ordinal) >= 0 &&
                            frameText.IndexOf("3.3%", StringComparison.Ordinal) >= 0,
                            "text=<" + frameText + ">");
                        Runner.Check("Console: TryFrameRedraw replaced old rows",
                            frameText.IndexOf("1.0%", StringComparison.Ordinal) < 0 &&
                            frameText.IndexOf("2.0%", StringComparison.Ordinal) < 0,
                            "text=<" + frameText + ">");
                        int h1 = frameText.IndexOf("NAME", StringComparison.Ordinal);
                        int h2 = h1 >= 0 ? frameText.IndexOf("NAME", h1 + 1, StringComparison.Ordinal) : -1;
                        Runner.Check("Console: TryFrameRedraw keeps single header",
                            h1 >= 0 && h2 < 0, "text=<" + frameText + ">");

                        // Non-columnar line (no double space) must not start a frame redraw.
                        consoleOut.Clear();
                        CallMethod(form, "ResetFrameTracking", Type.EmptyTypes, null);
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "plain_header", Color.White, 2 });
                        CallMethod(form, "AppendConsole", appendSig, new object[] { "plain_body", Color.White, 2 });
                        bool consumedPlain = (bool)CallMethod(form, "TryFrameRedraw",
                            new Type[] { typeof(string) }, new object[] { "plain_header" });
                        Runner.Check("Console: TryFrameRedraw ignores non-columnar header",
                            !consumedPlain, "");

                        // --- 4. Navigation Back / Forward / Up ---
                        Button btnBack = (Button)GetField(form, "btnBack");
                        Button btnFwd = (Button)GetField(form, "btnFwd");
                        Type[] strSig = new Type[] { typeof(string) };

                        Runner.CheckEq("Nav: initial path is rootDir",
                            rootDir, (string)GetField(form, "currentPath"));
                        Runner.Check("Nav: initial back/fwd disabled",
                            !btnBack.Enabled && !btnFwd.Enabled,
                            "back=" + btnBack.Enabled + " fwd=" + btnFwd.Enabled);

                        CallMethod(form, "Navigate", strSig, new object[] { childDir });
                        Runner.CheckEq("Nav: navigated to childDir",
                            childDir, (string)GetField(form, "currentPath"));
                        Runner.Check("Nav: back enabled, fwd disabled after Navigate",
                            btnBack.Enabled && !btnFwd.Enabled, "");

                        CallMethod(form, "Navigate", strSig, new object[] { grandDir });
                        Runner.CheckEq("Nav: navigated to grandDir",
                            grandDir, (string)GetField(form, "currentPath"));

                        CallMethod(form, "GoBack", Type.EmptyTypes, null);
                        Runner.CheckEq("Nav: GoBack returns to childDir",
                            childDir, (string)GetField(form, "currentPath"));
                        Runner.Check("Nav: back and fwd enabled after GoBack",
                            btnBack.Enabled && btnFwd.Enabled, "");

                        CallMethod(form, "GoForward", Type.EmptyTypes, null);
                        Runner.CheckEq("Nav: GoForward returns to grandDir",
                            grandDir, (string)GetField(form, "currentPath"));
                        Runner.Check("Nav: fwd disabled at tip", !btnFwd.Enabled, "");

                        // Branch pruning: GoBack -> Navigate(siblingDir) clears forward stack.
                        CallMethod(form, "GoBack", Type.EmptyTypes, null);
                        CallMethod(form, "Navigate", strSig, new object[] { siblingDir });
                        Runner.CheckEq("Nav: branch navigated to siblingDir",
                            siblingDir, (string)GetField(form, "currentPath"));
                        Runner.Check("Nav: branch navigation clears forward history",
                            !btnFwd.Enabled, "");

                        // GoUp moves to parent directory.
                        CallMethod(form, "GoUp", Type.EmptyTypes, null);
                        Runner.CheckEq("Nav: GoUp moves to parent rootDir",
                            rootDir, (string)GetField(form, "currentPath"));

                        // Nonexistent directory is ignored.
                        string missing = Path.Combine(rootDir, "does_not_exist_xyz");
                        CallMethod(form, "Navigate", strSig, new object[] { missing });
                        Runner.CheckEq("Nav: nonexistent dir leaves currentPath unchanged",
                            rootDir, (string)GetField(form, "currentPath"));
                    }
                }
                finally
                {
                    Loc.Lang = savedLang;
                }
            });
        }

        private static void TestOffscreenUiLayout()
        {
            RunOnSta(delegate()
            {
                string startDir = Path.Combine(Runner.tempDir, "ui_layout_dir");
                Directory.CreateDirectory(startDir);
                string stPath = Path.Combine(Runner.tempDir, "ui_layout_settings.ini");
                string savedLang = Loc.Lang;
                string[] langs = Loc.Languages;
                int[] fontSizes = new int[] { 9, 13 };
                var tabs = new List<string>();
                tabs.Add("Main");
                tabs.Add("Tools");

                try
                {
                    foreach (string lang in langs)
                    {
                        Loc.Lang = lang;
                        foreach (int fs in fontSizes)
                        {
                            string tag = lang + "/" + fs + "pt";
                            Settings st = new Settings();
                            st.Language = lang;
                            st.FontUiSize = fs;

                            // SettingsForm offscreen construction & layout sanity
                            using (var sf = new SettingsForm(st, stPath, new Rectangle(100, 100, 900, 800), tabs))
                            {
                                sf.CreateControl();
                                sf.PerformLayout();
                                Runner.Check("UI SettingsForm valid size " + tag,
                                    sf.ClientSize.Width >= 400 && sf.ClientSize.Height >= 300,
                                    sf.ClientSize.Width + "x" + sf.ClientSize.Height);

                                Panel scrollPanel = GetField(sf, "scrollPanel") as Panel;
                                Runner.Check("UI SettingsForm has scrollPanel " + tag,
                                    scrollPanel != null && scrollPanel.Controls.Count > 10,
                                    "count=" + (scrollPanel == null ? -1 : scrollPanel.Controls.Count));
                                if (scrollPanel != null)
                                {
                                    int badBounds = 0;
                                    int clippedRight = 0;
                                    int overlaps = 0;
                                    string firstBad = "";
                                    string firstClip = "";
                                    string firstOverlap = "";
                                    int availW = scrollPanel.ClientSize.Width;
                                    var visible = new List<Control>();
                                    MethodInfo miGetState = typeof(Control).GetMethod("GetState",
                                        BindingFlags.Instance | BindingFlags.NonPublic, null,
                                        new Type[] { typeof(int) }, null);

                                    foreach (Control c in scrollPanel.Controls)
                                    {
                                        if (c.Width <= 0 || c.Height <= 0 || c.Left < -2 || c.Top < -2)
                                        {
                                            badBounds++;
                                            if (firstBad.Length == 0)
                                                firstBad = c.GetType().Name + "(" + c.Text + "):" + c.Bounds;
                                        }
                                        // Control.Visible is always false while the parent Form is unshown;
                                        // GetState(2) (STATE_VISIBLE) reads the control's own Visible flag.
                                        bool ownVisible = miGetState != null
                                            ? (bool)miGetState.Invoke(c, new object[] { 2 })
                                            : true;
                                        if (ownVisible)
                                        {
                                            visible.Add(c);
                                            if (availW > 0 && c.Right > availW + 2)
                                            {
                                                clippedRight++;
                                                if (firstClip.Length == 0)
                                                    firstClip = c.GetType().Name + "(" + c.Text + "):right=" + c.Right + ">w=" + availW;
                                            }
                                        }
                                    }

                                    Runner.Check("UI SettingsForm audited visible controls " + tag,
                                        visible.Count > 10, "visible=" + visible.Count);

                                    // Check pairwise overlaps among visible sibling controls
                                    // (allowing 1px border touch).
                                    for (int i = 0; i < visible.Count; i++)
                                    {
                                        Rectangle a = visible[i].Bounds;
                                        for (int j = i + 1; j < visible.Count; j++)
                                        {
                                            Rectangle b = visible[j].Bounds;
                                            Rectangle inter = Rectangle.Intersect(a, b);
                                            if (inter.Width > 1 && inter.Height > 1)
                                            {
                                                overlaps++;
                                                if (firstOverlap.Length == 0)
                                                    firstOverlap = visible[i].GetType().Name + "(" + visible[i].Text + ") vs " +
                                                                   visible[j].GetType().Name + "(" + visible[j].Text + ") " + inter;
                                            }
                                        }
                                    }

                                    Runner.Check("UI SettingsForm control bounds valid " + tag,
                                        badBounds == 0, "bad=" + badBounds + " first=" + firstBad);
                                    Runner.Check("UI SettingsForm no right-edge clip " + tag,
                                        clippedRight == 0, "clipped=" + clippedRight + " first=" + firstClip);
                                    Runner.Check("UI SettingsForm no overlaps " + tag,
                                        overlaps == 0, "overlaps=" + overlaps + " first=" + firstOverlap);
                                }
                            }

                            // MiniExplorerForm offscreen construction & layout sanity
                            using (var me = new MiniExplorerForm(startDir, st, stPath))
                            {
                                me.CreateControl();
                                me.PerformLayout();
                                Runner.Check("UI MiniExplorerForm valid size " + tag,
                                    me.ClientSize.Width >= 700 && me.ClientSize.Height >= 450,
                                    me.ClientSize.Width + "x" + me.ClientSize.Height);

                                string[] mustExist = new string[]
                                {
                                    "btnBack", "btnFwd", "btnUp", "fileList",
                                    "consoleOut", "consoleIn", "bookmarksList", "crumbHost"
                                };
                                int badControls = 0;
                                string firstBad = "";
                                foreach (string fname in mustExist)
                                {
                                    Control c = GetField(me, fname) as Control;
                                    bool ok = c != null && c.Width > 0 && c.Height > 0 &&
                                              c.Left >= 0 && c.Top >= 0 &&
                                              c.Right <= me.ClientSize.Width + 2 &&
                                              c.Bottom <= me.ClientSize.Height + 2;
                                    if (!ok)
                                    {
                                        badControls++;
                                        if (firstBad.Length == 0)
                                            firstBad = fname + "=" + (c == null ? "null" : c.Bounds.ToString());
                                    }
                                }
                                Runner.Check("UI MiniExplorerForm controls in bounds " + tag,
                                    badControls == 0,
                                    "bad=" + badControls + " first=" + firstBad + " client=" + me.ClientSize);

                                Control fileList = (Control)GetField(me, "fileList");
                                Control consoleOut = (Control)GetField(me, "consoleOut");
                                Runner.Check("UI MiniExplorerForm fileList above consoleOut " + tag,
                                    fileList.Bottom <= consoleOut.Top,
                                    "fileList.Bottom=" + fileList.Bottom + " consoleOut.Top=" + consoleOut.Top);
                            }
                        }
                    }
                }
                finally
                {
                    Loc.Lang = savedLang;
                }
            });
        }
    }
}
