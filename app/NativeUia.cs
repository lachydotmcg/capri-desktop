using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    // Pure C# 5 COM bindings for UIAutomationCore.dll (CUIAutomation8 / UIA3).
    // Vtable slots verified directly against C:\Windows\System32\UIAutomationCore.dll 7.2.26100.1.
    // Property/pattern IDs verified against .NET Framework UIAutomationTypes.dll.
    [StructLayout(LayoutKind.Sequential)]
    internal struct UiaRect
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct UiaPoint
    {
        internal int X;
        internal int Y;
    }

    [ComImport, Guid("e22ad333-b25f-460c-83d0-0581107395c9")]
    internal class CUIAutomation8 { }

    [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationCondition { }

    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationElementArray
    {
        int get_Length();                                    // 3
        IUIAutomationElement GetElement(int index);          // 4
    }

    [ComImport, Guid("b32a92b5-bc25-4078-9c08-d7ee95c48e03"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationCacheRequest
    {
        void AddProperty(int propertyId);                    // 3
        void AddPattern(int patternId);                      // 4
        IUIAutomationCacheRequest Clone();                   // 5
        int get_TreeScope();                                 // 6
        void put_TreeScope(int scope);                       // 7
        IUIAutomationCondition get_TreeFilter();             // 8
        void put_TreeFilter(IUIAutomationCondition filter);  // 9
        int get_AutomationElementMode();                     // 10
        void put_AutomationElementMode(int mode);            // 11
    }

    [ComImport, Guid("fb377fbe-8ea6-46d5-9c73-6499642d3059"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationInvokePattern
    {
        void Invoke();                                       // 3
    }

    [ComImport, Guid("94cf8058-9b8d-4ab9-8bfd-4cd0a33c8c70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationTogglePattern
    {
        void Toggle();                                       // 3
        int get_CurrentToggleState();                        // 4
        int get_CachedToggleState();                         // 5
    }

    [ComImport, Guid("a94cd8b1-0844-4cd6-9d2d-640537ab39e9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationValuePattern
    {
        void SetValue([MarshalAs(UnmanagedType.BStr)] string value);            // 3
        [return: MarshalAs(UnmanagedType.BStr)] string get_CurrentValue();      // 4
        int get_CurrentIsReadOnly();                                            // 5
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedValue();       // 6
        int get_CachedIsReadOnly();                                             // 7
    }

    [ComImport, Guid("a8efa66a-0fda-421a-9194-38021f3578ea"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationSelectionItemPattern
    {
        void Select();                                       // 3
        void AddToSelection();                               // 4
        void RemoveFromSelection();                          // 5
        int get_CurrentIsSelected();                         // 6
        IUIAutomationElement get_CurrentSelectionContainer();// 7
        int get_CachedIsSelected();                          // 8
        IUIAutomationElement get_CachedSelectionContainer(); // 9
    }

    [ComImport, Guid("619be086-1f4e-4ee4-bafa-210128738730"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationExpandCollapsePattern
    {
        void Expand();                                       // 3
        void Collapse();                                     // 4
        int get_CurrentExpandCollapseState();                // 5
        int get_CachedExpandCollapseState();                 // 6
    }

    [ComImport, Guid("88f4d42a-e881-459d-a77c-73bbbb7e02dc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationScrollPattern
    {
        void Scroll(int horizontalAmount, int verticalAmount);              // 3
        void SetScrollPercent(double horizontalPercent, double vertical);   // 4
        double get_CurrentHorizontalScrollPercent();                        // 5
        double get_CurrentVerticalScrollPercent();                          // 6
        double get_CurrentHorizontalViewSize();                             // 7
        double get_CurrentVerticalViewSize();                               // 8
        int get_CurrentHorizontallyScrollable();                            // 9
        int get_CurrentVerticallyScrollable();                              // 10
        double get_CachedHorizontalScrollPercent();                         // 11
        double get_CachedVerticalScrollPercent();                           // 12
        double get_CachedHorizontalViewSize();                              // 13
        double get_CachedVerticalViewSize();                                // 14
        int get_CachedHorizontallyScrollable();                             // 15
        int get_CachedVerticallyScrollable();                               // 16
    }

    [ComImport, Guid("40cd37d4-c756-4b0c-8c6f-bddfeeb13b50"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationPropertyChangedEventHandler
    {
        void HandlePropertyChangedEvent(IUIAutomationElement sender, int propertyId, [MarshalAs(UnmanagedType.Struct)] object newValue);
    }

    [ComImport, Guid("e81d1b4e-11c5-42f8-9754-e7036c79f054"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationStructureChangedEventHandler
    {
        void HandleStructureChangedEvent(IUIAutomationElement sender, int changeType, [MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)] int[] runtimeId);
    }

    [ComImport, Guid("c270f6b5-5c69-4290-9745-7a7f97169468"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationFocusChangedEventHandler
    {
        void HandleFocusChangedEvent(IUIAutomationElement sender);
    }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationElement
    {
        void SetFocus();                                                                                                      // 3
        [return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)] int[] GetRuntimeId();                 // 4
        IUIAutomationElement FindFirst(int scope, IUIAutomationCondition condition);                                          // 5
        IUIAutomationElementArray FindAll(int scope, IUIAutomationCondition condition);                                       // 6
        IUIAutomationElement FindFirstBuildCache(int scope, IUIAutomationCondition condition, IUIAutomationCacheRequest c);   // 7
        IUIAutomationElementArray FindAllBuildCache(int scope, IUIAutomationCondition condition, IUIAutomationCacheRequest c);// 8
        IUIAutomationElement BuildUpdatedCache(IUIAutomationCacheRequest c);                                                  // 9
        [return: MarshalAs(UnmanagedType.Struct)] object GetCurrentPropertyValue(int propertyId);                             // 10
        [return: MarshalAs(UnmanagedType.Struct)] object GetCurrentPropertyValueEx(int propertyId, int ignoreDefault);        // 11
        [return: MarshalAs(UnmanagedType.Struct)] object GetCachedPropertyValue(int propertyId);                              // 12
        [return: MarshalAs(UnmanagedType.Struct)] object GetCachedPropertyValueEx(int propertyId, int ignoreDefault);         // 13
        void GetCurrentPatternAs(int patternId, ref Guid riid, out IntPtr pattern);                                           // 14
        void GetCachedPatternAs(int patternId, ref Guid riid, out IntPtr pattern);                                            // 15
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetCurrentPattern(int patternId);                                  // 16
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetCachedPattern(int patternId);                                   // 17
        IUIAutomationElement GetCachedParent();                                                                               // 18
        IUIAutomationElementArray GetCachedChildren();                                                                        // 19
        void _20(); void _21(); void _22(); void _23(); void _24(); void _25(); void _26(); void _27(); void _28(); void _29();
        void _30(); void _31(); void _32(); void _33(); void _34(); void _35(); void _36(); void _37(); void _38(); void _39();
        void _40(); void _41(); void _42(); void _43(); void _44(); void _45(); void _46(); void _47(); void _48(); void _49();
        void _50(); void _51();
        int get_CachedProcessId();                                               // 52
        int get_CachedControlType();                                             // 53
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedLocalizedControlType(); // 54
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedName();         // 55
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedAcceleratorKey(); // 56
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedAccessKey();    // 57
        int get_CachedHasKeyboardFocus();                                        // 58
        int get_CachedIsKeyboardFocusable();                                     // 59
        int get_CachedIsEnabled();                                               // 60
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedAutomationId(); // 61
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedClassName();    // 62
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedHelpText();     // 63
        int get_CachedCulture();                                                 // 64
        int get_CachedIsControlElement();                                        // 65
        int get_CachedIsContentElement();                                        // 66
        int get_CachedIsPassword();                                              // 67
        IntPtr get_CachedNativeWindowHandle();                                   // 68
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedItemType();     // 69
        int get_CachedIsOffscreen();                                             // 70
        int get_CachedOrientation();                                             // 71
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedFrameworkId();  // 72
        int get_CachedIsRequiredForForm();                                       // 73
        [return: MarshalAs(UnmanagedType.BStr)] string get_CachedItemStatus();   // 74
        void get_CachedBoundingRectangle(out UiaRect rect);                      // 75
    }

    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomation
    {
        int CompareElements(IUIAutomationElement a, IUIAutomationElement b);                                                 // 3
        int CompareRuntimeIds([MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)] int[] a, [MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)] int[] b); // 4
        IUIAutomationElement GetRootElement();                                   // 5
        IUIAutomationElement ElementFromHandle(IntPtr hwnd);                     // 6
        IUIAutomationElement ElementFromPoint(UiaPoint pt);                      // 7
        IUIAutomationElement GetFocusedElement();                                // 8
        IUIAutomationElement GetRootElementBuildCache(IUIAutomationCacheRequest c);               // 9
        IUIAutomationElement ElementFromHandleBuildCache(IntPtr hwnd, IUIAutomationCacheRequest c); // 10
        IUIAutomationElement ElementFromPointBuildCache(UiaPoint pt, IUIAutomationCacheRequest c);  // 11
        IUIAutomationElement GetFocusedElementBuildCache(IUIAutomationCacheRequest c);            // 12
        IntPtr CreateTreeWalker(IUIAutomationCondition condition);               // 13
        IntPtr get_ControlViewWalker();                                          // 14
        IntPtr get_ContentViewWalker();                                          // 15
        IntPtr get_RawViewWalker();                                              // 16
        IUIAutomationCondition get_RawViewCondition();                           // 17
        IUIAutomationCondition get_ControlViewCondition();                       // 18
        IUIAutomationCondition get_ContentViewCondition();                       // 19
        IUIAutomationCacheRequest CreateCacheRequest();                          // 20
        IUIAutomationCondition CreateTrueCondition();                            // 21
        IUIAutomationCondition CreateFalseCondition();                           // 22
        IUIAutomationCondition CreatePropertyCondition(int propertyId, [MarshalAs(UnmanagedType.Struct)] object value); // 23
        IUIAutomationCondition CreatePropertyConditionEx(int propertyId, [MarshalAs(UnmanagedType.Struct)] object value, int flags); // 24
        IUIAutomationCondition CreateAndCondition(IUIAutomationCondition a, IUIAutomationCondition b); // 25
        IntPtr _26(); IntPtr _27();
        IUIAutomationCondition CreateOrCondition(IUIAutomationCondition a, IUIAutomationCondition b);  // 28
        IntPtr _29(); IntPtr _30();
        IUIAutomationCondition CreateNotCondition(IUIAutomationCondition c);     // 31
        void _32(); void _33(); void _34();
        void AddPropertyChangedEventHandler(IUIAutomationElement element, int scope, IUIAutomationCacheRequest cacheRequest, IUIAutomationPropertyChangedEventHandler handler, [MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)] int[] propertyArray); // 35
        void RemovePropertyChangedEventHandler(IUIAutomationElement element, IUIAutomationPropertyChangedEventHandler handler); // 36
        void AddStructureChangedEventHandler(IUIAutomationElement element, int scope, IUIAutomationCacheRequest cacheRequest, IUIAutomationStructureChangedEventHandler handler); // 37
        void RemoveStructureChangedEventHandler(IUIAutomationElement element, IUIAutomationStructureChangedEventHandler handler); // 38
        void AddFocusChangedEventHandler(IUIAutomationCacheRequest cacheRequest, IUIAutomationFocusChangedEventHandler handler); // 39
        void RemoveFocusChangedEventHandler(IUIAutomationFocusChangedEventHandler handler); // 40
        void RemoveAllEventHandlers();                                           // 41
    }

    [ComImport, Guid("34723aff-0c9d-49d0-9896-7ab52df8cd8a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomation2
    {
        void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9();
        void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16(); void _17(); void _18(); void _19();
        void _20(); void _21(); void _22(); void _23(); void _24(); void _25(); void _26(); void _27(); void _28(); void _29();
        void _30(); void _31(); void _32(); void _33(); void _34(); void _35(); void _36(); void _37(); void _38(); void _39();
        void _40(); void _41(); void _42(); void _43(); void _44(); void _45(); void _46(); void _47(); void _48(); void _49();
        void _50(); void _51(); void _52(); void _53(); void _54(); void _55(); void _56(); void _57();
        int get_AutoSetFocus();                                                  // 58
        void put_AutoSetFocus(int autoSetFocus);                                 // 59
        uint get_ConnectionTimeout();                                            // 60
        void put_ConnectionTimeout(uint timeoutMs);                              // 61
        uint get_TransactionTimeout();                                           // 62
        void put_TransactionTimeout(uint timeoutMs);                             // 63
    }

    [ComImport, Guid("aae072da-29e3-413d-87a7-192dbf81ed10"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomation6
    {
        void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9();
        void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16(); void _17(); void _18(); void _19();
        void _20(); void _21(); void _22(); void _23(); void _24(); void _25(); void _26(); void _27(); void _28(); void _29();
        void _30(); void _31(); void _32(); void _33(); void _34(); void _35(); void _36(); void _37(); void _38(); void _39();
        void _40(); void _41(); void _42(); void _43(); void _44(); void _45(); void _46(); void _47(); void _48(); void _49();
        void _50(); void _51(); void _52(); void _53(); void _54(); void _55(); void _56(); void _57(); void _58(); void _59();
        void _60(); void _61(); void _62(); void _63(); void _64(); void _65(); void _66(); void _67(); void _68(); void _69();
        void _70(); void _71(); void _72();
        int get_ConnectionRecoveryBehavior();                                    // 73
        void put_ConnectionRecoveryBehavior(int behavior);                       // 74
        int get_CoalesceEvents();                                                // 75
        void put_CoalesceEvents(int options);                                    // 76
    }

    internal static class UiaIds
    {
        internal const int TreeScope_Element = 1, TreeScope_Children = 2, TreeScope_Descendants = 4, TreeScope_Subtree = 7;
        internal const int ModeNone = 0, ModeFull = 1;
        internal const int RuntimeId = 30000, BoundingRectangle = 30001, ControlType = 30003, Name = 30005;
        internal const int HasKeyboardFocus = 30008, IsKeyboardFocusable = 30009, IsEnabled = 30010;
        internal const int AutomationId = 30011, ClassName = 30012, IsPassword = 30019, NativeWindowHandle = 30020;
        internal const int IsOffscreen = 30022, FrameworkId = 30024, LocalizedControlType = 30004;
        internal const int IsExpandCollapseAvailable = 30028, IsInvokeAvailable = 30031, IsScrollAvailable = 30034;
        internal const int IsSelectionItemAvailable = 30036, IsToggleAvailable = 30041, IsValueAvailable = 30043;
        internal const int ValueValue = 30045, ValueIsReadOnly = 30046;
        internal const int ExpandCollapseState = 30070, SelectionItemIsSelected = 30079, ToggleState = 30086;
        internal const int InvokePattern = 10000, ValuePattern = 10002, ScrollPattern = 10004;
        internal const int ExpandCollapsePattern = 10005, SelectionItemPattern = 10010, TogglePattern = 10015;
        internal const int Button = 50000, CheckBox = 50002, ComboBox = 50003, Edit = 50004, Hyperlink = 50005;
        internal const int ListItem = 50007, MenuItem = 50011, RadioButton = 50013, Slider = 50015, Spinner = 50016;
        internal const int TabItem = 50019, Text = 50020, TreeItem = 50024, DataItem = 50029, Document = 50030, SplitButton = 50031;
        internal const int ScrollNoAmount = 2, ScrollLargeDecrement = 0, ScrollLargeIncrement = 4;
    }

    // Cached action metadata attached to a Target so TryUiaClick/TryUiaType/TryUiaScroll avoid speculative probe RPCs.
    internal sealed class UiaNode
    {
        internal IUIAutomationElement Element;
        internal int[] RuntimeId;
        internal IntPtr NativeHwnd;
        internal int ControlType;
        internal bool HasInvoke;
        internal bool HasToggle;
        internal bool HasSelection;
        internal bool HasExpand;
        internal bool HasValue;
        internal bool HasScroll;
        internal int ToggleState;
        internal bool IsSelected;
        internal int ExpandState;
        internal bool IsPassword;
        internal bool IsOffscreen;
        internal bool Focused;
    }

    internal sealed class NativeReadResult
    {
        internal readonly List<Target> Targets = new List<Target>();
        internal readonly List<string> Words = new List<string>();
        internal readonly List<UiaNode> ScrollNodes = new List<UiaNode>();
        internal string ActiveTabId;
    }

    internal static class NativeUia
    {
        private delegate bool EnumChildProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumChildProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out UiaRect rect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int size);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, NativeInput[] inputs, int size);

        [StructLayout(LayoutKind.Sequential)] private struct NativeInput { internal uint Type; internal NativeInputUnion Data; }
        [StructLayout(LayoutKind.Explicit)] private struct NativeInputUnion { [FieldOffset(0)] internal NativeKeyInput Key; [FieldOffset(0)] internal NativeMouseInput Mouse; }
        [StructLayout(LayoutKind.Sequential)] private struct NativeKeyInput { internal ushort Vk; internal ushort Scan; internal uint Flags; internal uint Time; internal IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] private struct NativeMouseInput { internal int Dx; internal int Dy; internal uint MouseData; internal uint Flags; internal uint Time; internal IntPtr Extra; }

        internal const uint ConnectionTimeoutMs = 250;
        internal const uint TransactionTimeoutMs = 600;
        internal const int MaxCachedTargets = 400;
        private const int MaxSubtreeNodes = 2500;
        private const int MaxTreeDepth = 36;

        private static readonly int[] TargetKinds = {
            UiaIds.Button, UiaIds.SplitButton, UiaIds.CheckBox, UiaIds.RadioButton, UiaIds.ComboBox,
            UiaIds.Edit, UiaIds.Document, UiaIds.Hyperlink, UiaIds.ListItem, UiaIds.MenuItem,
            UiaIds.TabItem, UiaIds.TreeItem, UiaIds.DataItem, UiaIds.Slider, UiaIds.Spinner
        };

        private static readonly int[] BulkProps = {
            UiaIds.RuntimeId, UiaIds.ControlType, UiaIds.Name, UiaIds.BoundingRectangle,
            UiaIds.IsEnabled, UiaIds.IsPassword, UiaIds.HasKeyboardFocus, UiaIds.IsKeyboardFocusable,
            UiaIds.IsOffscreen, UiaIds.NativeWindowHandle, UiaIds.LocalizedControlType,
            UiaIds.IsInvokeAvailable, UiaIds.IsToggleAvailable, UiaIds.IsSelectionItemAvailable,
            UiaIds.IsExpandCollapseAvailable, UiaIds.IsValueAvailable, UiaIds.IsScrollAvailable,
            UiaIds.ToggleState, UiaIds.SelectionItemIsSelected, UiaIds.ExpandCollapseState
        };

        private static readonly object createGate = new object();
        private static IUIAutomation mtaUia;
        private static IUIAutomationCacheRequest mtaSubtreeCache;
        private static IUIAutomationCacheRequest mtaElementCache;
        private static IUIAutomationCondition mtaWantedCondition;

        // Creates and configures a CUIAutomation8 instance with bounded timeouts and event coalescing.
        // MUST be called on an MTA thread (never a WinForms STA UI thread) to prevent COM deadlocks.
        internal static IUIAutomation CreateConfigured()
        {
            IUIAutomation uia = (IUIAutomation)new CUIAutomation8();
            IUIAutomation2 u2 = uia as IUIAutomation2;
            if (u2 != null)
            {
                u2.put_ConnectionTimeout(ConnectionTimeoutMs);
                u2.put_TransactionTimeout(TransactionTimeoutMs);
            }
            IUIAutomation6 u6 = uia as IUIAutomation6;
            if (u6 != null)
            {
                u6.put_ConnectionRecoveryBehavior(1); // ConnectionRecoveryBehaviorOptions_Enabled
                u6.put_CoalesceEvents(1);             // CoalesceEventsOptions_Enabled
            }
            return uia;
        }

        internal static bool EnsureMta(out IUIAutomation uia, out IUIAutomationCacheRequest subtreeCache, out IUIAutomationCacheRequest elementCache, out IUIAutomationCondition wantedCond)
        {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            {
                // Run via MTA worker rather than risking STA UIA re-entrancy deadlock.
                uia = null; subtreeCache = null; elementCache = null; wantedCond = null;
                return false;
            }
            lock (createGate)
            {
                if (mtaUia == null)
                {
                    mtaUia = CreateConfigured();
                    mtaSubtreeCache = BuildCache(mtaUia, true);
                    mtaElementCache = BuildCache(mtaUia, false);
                    mtaWantedCondition = BuildWantedCondition(mtaUia);
                }
                uia = mtaUia;
                subtreeCache = mtaSubtreeCache;
                elementCache = mtaElementCache;
                wantedCond = mtaWantedCondition;
                return true;
            }
        }

        internal static void ResetMta()
        {
            lock (createGate)
            {
                mtaUia = null;
                mtaSubtreeCache = null;
                mtaElementCache = null;
                mtaWantedCondition = null;
            }
        }

        private static IUIAutomationCacheRequest BuildCache(IUIAutomation uia, bool subtree)
        {
            IUIAutomationCacheRequest cr = uia.CreateCacheRequest();
            cr.put_TreeScope(subtree ? UiaIds.TreeScope_Subtree : UiaIds.TreeScope_Element);
            cr.put_AutomationElementMode(UiaIds.ModeFull);
            if (subtree) cr.put_TreeFilter(uia.get_ControlViewCondition());
            for (int i = 0; i < BulkProps.Length; i++) cr.AddProperty(BulkProps[i]);
            return cr;
        }

        // Exact 16-OR + IsOffscreen==false filter (never TrueCondition on Chromium: 2.7x slower in real Chrome [M]!).
        private static IUIAutomationCondition BuildWantedCondition(IUIAutomation uia)
        {
            IUIAutomationCondition orKinds = uia.CreatePropertyCondition(UiaIds.ControlType, TargetKinds[0]);
            for (int i = 1; i < TargetKinds.Length; i++)
                orKinds = uia.CreateOrCondition(orKinds, uia.CreatePropertyCondition(UiaIds.ControlType, TargetKinds[i]));
            orKinds = uia.CreateOrCondition(orKinds, uia.CreatePropertyCondition(UiaIds.ControlType, UiaIds.Text));
            return uia.CreateAndCondition(uia.CreatePropertyCondition(UiaIds.IsOffscreen, false), orKinds);
        }

        internal static bool IsTargetKind(int ct)
        {
            for (int i = 0; i < TargetKinds.Length; i++) if (TargetKinds[i] == ct) return true;
            return false;
        }

        internal static string RoleOf(int ct)
        {
            if (ct == UiaIds.Edit || ct == UiaIds.Document) return "box";
            if (ct == UiaIds.ComboBox) return "dropdown";
            if (ct == UiaIds.Hyperlink) return "link";
            if (ct == UiaIds.CheckBox) return "checkbox";
            if (ct == UiaIds.RadioButton) return "option";
            if (ct == UiaIds.TabItem) return "tab";
            if (ct == UiaIds.MenuItem) return "menu item";
            if (ct == UiaIds.ListItem || ct == UiaIds.TreeItem || ct == UiaIds.DataItem) return "item";
            if (ct == UiaIds.Slider) return "slider";
            if (ct == UiaIds.Spinner) return "spinner";
            return "button";
        }

        internal static string FormatRuntimeId(int[] id)
        {
            if (id == null || id.Length == 0) return null;
            StringBuilder sb = new StringBuilder(id.Length * 4);
            for (int i = 0; i < id.Length; i++)
            {
                if (i > 0) sb.Append('.');
                sb.Append(id[i].ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static bool BoolProp(IUIAutomationElement el, int propId)
        {
            try
            {
                object v = el.GetCachedPropertyValue(propId);
                return v is bool && (bool)v;
            }
            catch (Exception) { return false; }
        }

        private static int IntProp(IUIAutomationElement el, int propId, int fallback)
        {
            try
            {
                object v = el.GetCachedPropertyValue(propId);
                if (v is int) return (int)v;
            }
            catch (Exception) { }
            return fallback;
        }

        private static int[] RidProp(IUIAutomationElement el)
        {
            try
            {
                object v = el.GetCachedPropertyValue(UiaIds.RuntimeId);
                return v as int[];
            }
            catch (Exception) { return null; }
        }

        // Fast EnumChildWindows discovery for flat Win32/WinForms dialogs (0.04-0.11 ms [M]).
        // Returns false when window is Chromium/Electron/WPF/WinUI (single-HWND container).
        internal static List<IntPtr> EnumFlatControls(IntPtr window)
        {
            List<IntPtr> children = new List<IntPtr>();
            EnumChildWindows(window, delegate(IntPtr ch, IntPtr lp)
            {
                if (IsWindowVisible(ch) && IsWindowEnabled(ch)) children.Add(ch);
                return children.Count < MaxCachedTargets;
            }, IntPtr.Zero);
            return children;
        }

        private static bool LooksWin32Class(string cls, out string role)
        {
            role = null;
            if (string.IsNullOrEmpty(cls)) return false;
            if (cls.Equals("Button", StringComparison.OrdinalIgnoreCase) || cls.IndexOf(".BUTTON.", StringComparison.OrdinalIgnoreCase) >= 0) { role = "button"; return true; }
            if (cls.Equals("Edit", StringComparison.OrdinalIgnoreCase) || cls.IndexOf(".EDIT.", StringComparison.OrdinalIgnoreCase) >= 0 || cls.IndexOf("RichEdit", StringComparison.OrdinalIgnoreCase) >= 0) { role = "box"; return true; }
            if (cls.Equals("ComboBox", StringComparison.OrdinalIgnoreCase) || cls.IndexOf(".COMBOBOX.", StringComparison.OrdinalIgnoreCase) >= 0) { role = "dropdown"; return true; }
            return false;
        }

        // Primary Chromium/Electron/WPF reader: ElementFromHandleBuildCache(TreeScope_Subtree, ControlViewCondition) 1-RPC.
        // Falls back to FindAllBuildCache(16-OR + IsOffscreen==false) if Subtree returns empty or misses elements.
        // Runs synchronously on caller's MTA thread; callers on STA must dispatch through RunMta.
        internal static NativeReadResult ReadWindow(IntPtr window, Rectangle bounds, int maxTargets)
        {
            NativeReadResult result = new NativeReadResult();
            if (window == IntPtr.Zero || maxTargets <= 0) return result;
            IUIAutomation uia;
            IUIAutomationCacheRequest subtreeCache, elementCache;
            IUIAutomationCondition wantedCond;
            if (!EnsureMta(out uia, out subtreeCache, out elementCache, out wantedCond))
                return RunOnMta<NativeReadResult>(delegate { return ReadWindow(window, bounds, maxTargets); }, 2500) ?? result;

            HashSet<string> seen = new HashSet<string>();
            Rectangle screen = System.Windows.Forms.SystemInformation.VirtualScreen;
            Rectangle clip = Rectangle.Intersect(bounds, screen);
            bool subtreeOk = false;

            try
            {
                IUIAutomationElement root = uia.ElementFromHandleBuildCache(window, subtreeCache);
                if (root != null)
                {
                    int visited = 0;
                    WalkCached(root, 0, clip, seen, result, ref visited);
                    subtreeOk = visited > 1 || result.Targets.Count > 0;
                }
            }
            catch (COMException) { subtreeOk = false; }
            catch (InvalidCastException) { subtreeOk = false; }

            if (!subtreeOk)
            {
                try
                {
                    IUIAutomationElement root = uia.ElementFromHandle(window);
                    if (root != null)
                    {
                        IUIAutomationElementArray arr = root.FindAllBuildCache(UiaIds.TreeScope_Descendants, wantedCond, elementCache);
                        if (arr != null)
                        {
                            int len = arr.get_Length();
                            for (int i = 0; i < len && result.Targets.Count < maxTargets; i++)
                                CollectElement(arr.GetElement(i), clip, seen, result);
                        }
                    }
                }
                catch (COMException) { }
            }

            // Flat Win32 fallback when UIA returns nothing (or only window chrome) on a dialog with child HWNDs.
            if (result.Targets.Count == 0)
            {
                List<IntPtr> kids = EnumFlatControls(window);
                if (kids.Count >= 2)
                {
                    StringBuilder cls = new StringBuilder(128);
                    StringBuilder txt = new StringBuilder(128);
                    for (int i = 0; i < kids.Count && result.Targets.Count < maxTargets; i++)
                    {
                        IntPtr ch = kids[i];
                        cls.Length = 0;
                        GetClassName(ch, cls, cls.Capacity);
                        string role;
                        if (!LooksWin32Class(cls.ToString(), out role)) continue;
                        UiaRect ur;
                        if (!GetWindowRect(ch, out ur)) continue;
                        Rectangle shown = Rectangle.Intersect(Rectangle.FromLTRB(ur.Left, ur.Top, ur.Right, ur.Bottom), clip);
                        if (shown.Width < 2 || shown.Height < 2) continue;
                        txt.Length = 0;
                        GetWindowText(ch, txt, txt.Capacity);
                        string name = Clean(txt.ToString(), 60);
                        bool typable = role == "box" || role == "dropdown";
                        if (name.Length == 0 && !typable) continue;
                        result.Targets.Add(new Target
                        {
                            Id = "hwnd:" + ch.ToInt64().ToString(CultureInfo.InvariantCulture),
                            Role = role,
                            Name = name,
                            Box = shown,
                            Line = typable,
                            Native = new UiaNode { NativeHwnd = ch, ControlType = typable ? UiaIds.Edit : UiaIds.Button }
                        });
                    }
                }
            }

            // Sort in reading order and keep up to maxTargets (400) prioritizing Focused/Edit/Button before Link/Item.
            Comparison<Target> reading = delegate(Target a, Target b)
            {
                int row = (a.Box.Top / 12).CompareTo(b.Box.Top / 12);
                return row != 0 ? row : a.Box.Left.CompareTo(b.Box.Left);
            };
            result.Targets.Sort(reading);
            if (result.Targets.Count > maxTargets)
            {
                List<Target> kept = new List<Target>(maxTargets);
                for (int rank = 0; rank < 3 && kept.Count < maxTargets; rank++)
                    for (int i = 0; i < result.Targets.Count && kept.Count < maxTargets; i++)
                        if (RankOf(result.Targets[i]) == rank) kept.Add(result.Targets[i]);
                kept.Sort(reading);
                result.Targets.Clear();
                result.Targets.AddRange(kept);
            }
            for (int i = 0; i < result.Targets.Count; i++) result.Targets[i].Number = i + 1;
            return result;
        }

        private static int RankOf(Target t)
        {
            if (t.Focused || t.Role == "box" || t.Role == "dropdown") return 0;
            if (t.Role == "link" || t.Role == "item") return 2;
            return 1;
        }

        private static void WalkCached(IUIAutomationElement node, int depth, Rectangle clip, HashSet<string> seen, NativeReadResult result, ref int visited)
        {
            if (node == null || visited >= MaxSubtreeNodes || depth > MaxTreeDepth) return;
            visited++;
            if (depth > 0) CollectElement(node, clip, seen, result);
            IUIAutomationElementArray kids = null;
            try { kids = node.GetCachedChildren(); }
            catch (COMException) { return; }
            if (kids == null) return;
            int len = kids.get_Length();
            for (int i = 0; i < len && visited < MaxSubtreeNodes; i++)
            {
                IUIAutomationElement child = null;
                try { child = kids.GetElement(i); }
                catch (COMException) { continue; }
                WalkCached(child, depth + 1, clip, seen, result, ref visited);
            }
        }

        private static void CollectElement(IUIAutomationElement el, Rectangle clip, HashSet<string> seen, NativeReadResult result)
        {
            if (el == null) return;
            try
            {
                if (el.get_CachedIsEnabled() == 0) return;
                bool offscreen = el.get_CachedIsOffscreen() != 0;
                bool hasScroll = BoolProp(el, UiaIds.IsScrollAvailable);
                int ct = el.get_CachedControlType();
                int[] rid = RidProp(el);
                IntPtr nativeHwnd = el.get_CachedNativeWindowHandle();
                bool isPassword = el.get_CachedIsPassword() != 0;

                if (hasScroll && !offscreen && result.ScrollNodes.Count < 16)
                {
                    result.ScrollNodes.Add(new UiaNode { Element = el, RuntimeId = rid, NativeHwnd = nativeHwnd, ControlType = ct, HasScroll = true, IsPassword = isPassword });
                }

                if (offscreen) return;
                bool isText = ct == UiaIds.Text;
                if (!isText && !IsTargetKind(ct)) return;

                UiaRect ur;
                el.get_CachedBoundingRectangle(out ur);
                int w = ur.Right - ur.Left, h = ur.Bottom - ur.Top;
                if (w < 2 || h < 2) return;
                Rectangle shown = Rectangle.Intersect(Rectangle.FromLTRB(ur.Left, ur.Top, ur.Right, ur.Bottom), clip);
                if (shown.Width < 2 || shown.Height < 2) return;

                string rawName = el.get_CachedName();
                string name = Clean(rawName, 60);
                if (isText)
                {
                    if (name.Length >= 2 && result.Words.Count < 25 && !result.Words.Contains(name)) result.Words.Add(name);
                    return;
                }

                bool focused = el.get_CachedHasKeyboardFocus() != 0;
                bool focusable = el.get_CachedIsKeyboardFocusable() != 0;
                bool typable = ct == UiaIds.Edit || ct == UiaIds.ComboBox || (ct == UiaIds.Document && focusable);
                if (name.Length == 0 && !typable && ct != UiaIds.CheckBox) return;

                string key = ct.ToString(CultureInfo.InvariantCulture) + "|" + name + "|" + (shown.X / 4) + "|" + (shown.Y / 4);
                if (!seen.Add(key)) return;

                bool hasValue = BoolProp(el, UiaIds.IsValueAvailable);
                bool hasSelection = BoolProp(el, UiaIds.IsSelectionItemAvailable);
                bool isSelected = hasSelection && BoolProp(el, UiaIds.SelectionItemIsSelected);
                if (ct == UiaIds.TabItem && isSelected && result.ActiveTabId == null)
                    result.ActiveTabId = FormatRuntimeId(rid);

                // Security invariant: NEVER read ValuePattern.Value on password boxes, and never bulk-fetch Value across non-editable controls.
                // Only read live Value on focused/editable non-password controls.
                string value = null, fullText = null;
                if (typable && !isPassword && hasValue && focused)
                {
                    try
                    {
                        IUIAutomationValuePattern vp = el.GetCurrentPattern(UiaIds.ValuePattern) as IUIAutomationValuePattern;
                        if (vp != null)
                        {
                            fullText = vp.get_CurrentValue();
                            if (fullText != null) value = Clean(fullText, 60);
                        }
                    }
                    catch (COMException) { }
                }

                UiaNode meta = new UiaNode
                {
                    Element = el,
                    RuntimeId = rid,
                    NativeHwnd = nativeHwnd,
                    ControlType = ct,
                    HasInvoke = BoolProp(el, UiaIds.IsInvokeAvailable),
                    HasToggle = BoolProp(el, UiaIds.IsToggleAvailable),
                    HasSelection = hasSelection,
                    HasExpand = BoolProp(el, UiaIds.IsExpandCollapseAvailable),
                    HasValue = hasValue,
                    HasScroll = hasScroll,
                    ToggleState = IntProp(el, UiaIds.ToggleState, 0),
                    IsSelected = isSelected,
                    ExpandState = IntProp(el, UiaIds.ExpandCollapseState, 0),
                    IsPassword = isPassword,
                    IsOffscreen = false,
                    Focused = focused
                };

                result.Targets.Add(new Target
                {
                    Id = FormatRuntimeId(rid),
                    Role = RoleOf(ct),
                    Name = name,
                    Value = value,
                    Text = focused ? fullText : null,
                    Box = shown,
                    Secret = isPassword,
                    Focused = focused,
                    Line = ct == UiaIds.Edit || ct == UiaIds.ComboBox,
                    Page = ct == UiaIds.Document,
                    Native = meta
                });
            }
            catch (COMException) { }
        }

        // Single-RPC cached pattern click (zero speculative TryGetCurrentPattern probes!).
        // Returns false on ElementNotAvailable/InvalidOperationException so caller falls back to physical Click.
        internal static bool TryClick(Target target)
        {
            if (target == null || target.Native == null) return false;
            UiaNode n = target.Native;
            if (n.Element != null)
            {
                try
                {
                    if (n.HasToggle)
                    {
                        IUIAutomationTogglePattern tp = n.Element.GetCurrentPattern(UiaIds.TogglePattern) as IUIAutomationTogglePattern;
                        if (tp != null) { tp.Toggle(); return true; }
                    }
                    if (n.HasInvoke)
                    {
                        IUIAutomationInvokePattern ip = n.Element.GetCurrentPattern(UiaIds.InvokePattern) as IUIAutomationInvokePattern;
                        if (ip != null) { ip.Invoke(); return true; }
                    }
                    if (n.HasSelection)
                    {
                        IUIAutomationSelectionItemPattern sp = n.Element.GetCurrentPattern(UiaIds.SelectionItemPattern) as IUIAutomationSelectionItemPattern;
                        if (sp != null) { sp.Select(); return true; }
                    }
                    if (n.HasExpand)
                    {
                        IUIAutomationExpandCollapsePattern ep = n.Element.GetCurrentPattern(UiaIds.ExpandCollapsePattern) as IUIAutomationExpandCollapsePattern;
                        if (ep != null)
                        {
                            if (ep.get_CurrentExpandCollapseState() == 0) ep.Expand();
                            else ep.Collapse();
                            return true;
                        }
                    }
                }
                catch (Exception) { }
            }
            if (n.NativeHwnd != IntPtr.Zero)
            {
                try
                {
                    if (target.Role == "button")
                    {
                        PostMessage(n.NativeHwnd, 0x00F5, IntPtr.Zero, IntPtr.Zero); // BM_CLICK
                        return true;
                    }
                    int cx = Math.Max(2, target.Box.Width / 2);
                    int cy = Math.Max(2, target.Box.Height / 2);
                    IntPtr lp = new IntPtr((cy << 16) | (cx & 0xFFFF));
                    PostMessage(n.NativeHwnd, 0x0201, new IntPtr(1), lp);
                    PostMessage(n.NativeHwnd, 0x0202, IntPtr.Zero, lp);
                    return true;
                }
                catch (Exception) { }
            }
            return false;
        }

        // Fixed Chromium/Electron ValuePattern.SetValue + Enter (critic U4 compliant!):
        // Callers MUST run Computer.Risk() (including enter=yes), Typist, IsPassword, CardBox, and PersonalBox BEFORE calling!
        // When nativeHwnd == 0 and pressEnter == true: calls SetFocus(), verifies BOTH GetForegroundWindow() == expectedHwnd
        // AND live HasKeyboardFocus / CompareRuntimeIds match BEFORE sending batched SendInput(VK_RETURN).
        internal static bool TryType(Target target, string text, bool pressEnter, IntPtr expectedHwnd, bool allowSecret)
        {
            if (target == null || target.Native == null || target.Native.Element == null || text == null) return false;
            UiaNode n = target.Native;
            if (!allowSecret && (target.Secret || n.IsPassword)) return false;
            if (!n.HasValue) return false;
            try
            {
                // Live password re-check immediately before mutation.
                object livePw = n.Element.GetCurrentPropertyValue(UiaIds.IsPassword);
                if (!allowSecret && livePw is bool && (bool)livePw) return false;

                IUIAutomationValuePattern vp = n.Element.GetCurrentPattern(UiaIds.ValuePattern) as IUIAutomationValuePattern;
                if (vp == null || vp.get_CurrentIsReadOnly() != 0) return false;
                vp.SetValue(text);
                if (!pressEnter) return true;

                if (n.NativeHwnd != IntPtr.Zero)
                {
                    PostMessage(n.NativeHwnd, 0x0100, new IntPtr(0x0D), IntPtr.Zero);
                    PostMessage(n.NativeHwnd, 0x0101, new IntPtr(0x0D), IntPtr.Zero);
                    return true;
                }

                // Web / Electron DOM input (nativeHwnd == 0): focus explicitly and verify focus identity before Enter!
                n.Element.SetFocus();
                if (GetForegroundWindow() != expectedHwnd) return false;
                bool focusMatch = false;
                object hf = n.Element.GetCurrentPropertyValue(UiaIds.HasKeyboardFocus);
                if (hf is bool && (bool)hf) focusMatch = true;
                else if (n.RuntimeId != null && n.RuntimeId.Length > 0)
                {
                    IUIAutomation uia; IUIAutomationCacheRequest sc, ec; IUIAutomationCondition wc;
                    if (EnsureMta(out uia, out sc, out ec, out wc))
                    {
                        IUIAutomationElement focused = uia.GetFocusedElement();
                        if (focused != null && uia.CompareRuntimeIds(focused.GetRuntimeId(), n.RuntimeId) != 0)
                            focusMatch = true;
                    }
                }
                if (!focusMatch) return false;

                NativeInput[] ret = new NativeInput[2];
                ret[0].Type = 1; ret[0].Data.Key.Vk = 0x0D; ret[0].Data.Key.Flags = 0;
                ret[1].Type = 1; ret[1].Data.Key.Vk = 0x0D; ret[1].Data.Key.Flags = 2;
                SendInput(2, ret, Marshal.SizeOf(typeof(NativeInput)));
                return true;
            }
            catch (Exception) { return false; }
        }

        // Scroll using pre-cached ScrollPattern containers from Sight (zero FindAll scans!).
        internal static bool TryScroll(IList<UiaNode> cachedScrollNodes, string direction)
        {
            if (cachedScrollNodes == null || cachedScrollNodes.Count == 0) return false;
            int amount = direction == "up" ? UiaIds.ScrollLargeDecrement : UiaIds.ScrollLargeIncrement;
            for (int i = 0; i < cachedScrollNodes.Count; i++)
            {
                UiaNode n = cachedScrollNodes[i];
                if (n == null || n.Element == null || !n.HasScroll) continue;
                try
                {
                    IUIAutomationScrollPattern sp = n.Element.GetCurrentPattern(UiaIds.ScrollPattern) as IUIAutomationScrollPattern;
                    if (sp != null && sp.get_CurrentVerticallyScrollable() != 0)
                    {
                        sp.Scroll(UiaIds.ScrollNoAmount, amount);
                        return true;
                    }
                }
                catch (Exception) { }
            }
            return false;
        }

        // Single-RPC cached active-tab reader (replaces uncached TreeWalker BFS in Computer.ReadActiveTab).
        internal static string ReadActiveTab(IntPtr window)
        {
            if (window == IntPtr.Zero) return null;
            IUIAutomation uia; IUIAutomationCacheRequest sc, ec; IUIAutomationCondition wc;
            if (!EnsureMta(out uia, out sc, out ec, out wc))
                return RunOnMta<string>(delegate { return ReadActiveTab(window); }, 1200);
            try
            {
                IUIAutomationElement root = uia.ElementFromHandleBuildCache(window, sc);
                if (root == null) return null;
                string selected = null;
                int visited = 0;
                Queue<IUIAutomationElement> q = new Queue<IUIAutomationElement>();
                Queue<int> depths = new Queue<int>();
                q.Enqueue(root); depths.Enqueue(0);
                while (q.Count > 0 && visited++ < 256)
                {
                    IUIAutomationElement el = q.Dequeue();
                    int depth = depths.Dequeue();
                    int ct = el.get_CachedControlType();
                    if (ct == UiaIds.Document) continue;
                    if (ct == UiaIds.TabItem)
                    {
                        if (el.get_CachedIsOffscreen() == 0 && BoolProp(el, UiaIds.SelectionItemIsSelected))
                        {
                            string id = FormatRuntimeId(RidProp(el));
                            if (string.IsNullOrEmpty(id) || selected != null) return null;
                            selected = id;
                        }
                        continue;
                    }
                    if (depth >= 8) continue;
                    IUIAutomationElementArray kids = el.GetCachedChildren();
                    if (kids == null) continue;
                    int len = kids.get_Length();
                    for (int i = 0; i < len; i++)
                    {
                        if (q.Count >= 256) return null;
                        q.Enqueue(kids.GetElement(i));
                        depths.Enqueue(depth + 1);
                    }
                }
                return q.Count == 0 ? selected : null;
            }
            catch (Exception) { return null; }
        }

        // Single-RPC cached page outline for TreeEyes (replaces uncached TreeWalker.ControlViewWalker loop).
        internal static List<Target> ReadOutline(IntPtr window, int maxNodes, int maxMs)
        {
            if (window == IntPtr.Zero || maxNodes <= 0) return new List<Target>();
            IUIAutomation uia; IUIAutomationCacheRequest sc, ec; IUIAutomationCondition wc;
            if (!EnsureMta(out uia, out sc, out ec, out wc))
                return RunOnMta<List<Target>>(delegate { return ReadOutline(window, maxNodes, maxMs); }, Math.Max(500, maxMs + 500)) ?? new List<Target>();
            List<Target> found = new List<Target>();
            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                IUIAutomationElement root = uia.ElementFromHandleBuildCache(window, sc);
                if (root == null) return found;
                int seen = 0;
                Stack<IUIAutomationElement> stack = new Stack<IUIAutomationElement>();
                stack.Push(root);
                while (stack.Count > 0 && seen < maxNodes && clock.ElapsedMilliseconds < maxMs)
                {
                    IUIAutomationElement node = stack.Pop();
                    seen++;
                    int ct = node.get_CachedControlType();
                    string loc = "";
                    try { loc = node.get_CachedLocalizedControlType() ?? ""; } catch (COMException) { }
                    string name = Clean(node.get_CachedName(), 200);
                    if (string.Equals(loc, "heading", StringComparison.OrdinalIgnoreCase))
                    {
                        if (name.Length > 0) found.Add(new Target { Role = "heading", Name = name });
                    }
                    else if (ct == UiaIds.Button && name.Length > 0) found.Add(new Target { Role = "button", Name = name });
                    else if (ct == UiaIds.Hyperlink)
                    {
                        string val = "";
                        if (BoolProp(node, UiaIds.IsValueAvailable))
                        {
                            try { IUIAutomationValuePattern vp = node.GetCurrentPattern(UiaIds.ValuePattern) as IUIAutomationValuePattern; if (vp != null) val = Clean(vp.get_CurrentValue(), 300); }
                            catch (COMException) { }
                        }
                        if (name.Length > 0 || val.Length > 0) found.Add(new Target { Role = "link", Name = name, Value = val });
                    }
                    else if (ct == UiaIds.CheckBox && name.Length > 0)
                    {
                        int ts = IntProp(node, UiaIds.ToggleState, 0);
                        found.Add(new Target { Role = "checkbox", Name = name, Value = ts == 1 ? "on" : "off" });
                    }
                    else if (ct == UiaIds.Edit || ct == UiaIds.ComboBox)
                    {
                        bool pw = node.get_CachedIsPassword() != 0;
                        string val = "";
                        if (!pw && BoolProp(node, UiaIds.IsValueAvailable))
                        {
                            try { IUIAutomationValuePattern vp = node.GetCurrentPattern(UiaIds.ValuePattern) as IUIAutomationValuePattern; if (vp != null) val = Clean(vp.get_CurrentValue(), 200); }
                            catch (COMException) { }
                        }
                        if (name.Length > 0 || val.Length > 0 || pw) found.Add(new Target { Role = "box", Name = name, Value = val, Line = true, Secret = pw });
                    }
                    IUIAutomationElementArray kids = null;
                    try { kids = node.GetCachedChildren(); } catch (COMException) { }
                    if (kids != null)
                    {
                        int len = kids.get_Length();
                        for (int i = len - 1; i >= 0; i--) stack.Push(kids.GetElement(i));
                    }
                }
            }
            catch (Exception) { }
            return found;
        }

        internal static bool IsElementPassword(IntPtr hwnd, int[] runtimeId)
        {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            {
                bool res = false;
                RunOnMta<object>(delegate { res = IsElementPassword(hwnd, runtimeId); return null; }, 200);
                return res;
            }
            try
            {
                IUIAutomation uia; IUIAutomationCacheRequest sc, ec; IUIAutomationCondition wc;
                if (!EnsureMta(out uia, out sc, out ec, out wc)) return false;
                IUIAutomationElement focused = uia.GetFocusedElement();
                if (focused == null) return false;
                object pw = focused.GetCurrentPropertyValue(UiaIds.IsPassword);
                return pw is bool && (bool)pw;
            }
            catch (Exception) { return false; }
        }

        internal static T RunOnMta<T>(Func<T> work, int timeoutMs) where T : class
        {
            T result = null;
            ManualResetEventSlim done = new ManualResetEventSlim(false);
            Thread t = new Thread(delegate()
            {
                try { result = work(); }
                catch (Exception) { }
                finally { done.Set(); }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            done.Wait(timeoutMs);
            done.Dispose();
            return result;
        }

        private static string Clean(string raw, int max)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = Regex.Replace(raw, @"\s+", " ").Trim();
            return s.Length > max ? s.Substring(0, max - 3) + "..." : s;
        }

        internal static string Smoke()
        {
            string err = RunOnMta<string>(delegate
            {
                IUIAutomation uia = CreateConfigured();
                if (uia == null) return "FAIL NativeUia: CUIAutomation8 returned null";
                IUIAutomation2 u2 = uia as IUIAutomation2;
                if (u2 == null || u2.get_ConnectionTimeout() != ConnectionTimeoutMs || u2.get_TransactionTimeout() != TransactionTimeoutMs)
                    return "FAIL NativeUia: IUIAutomation2 timeout mismatch";
                IUIAutomation6 u6 = uia as IUIAutomation6;
                if (u6 == null || u6.get_ConnectionRecoveryBehavior() != 1 || u6.get_CoalesceEvents() != 1)
                    return "FAIL NativeUia: IUIAutomation6 recovery/coalesce mismatch";
                IUIAutomationCacheRequest cr = BuildCache(uia, true);
                if (cr.get_TreeScope() != UiaIds.TreeScope_Subtree || cr.get_AutomationElementMode() != UiaIds.ModeFull)
                    return "FAIL NativeUia: CacheRequest mismatch";
                int[] ids = { UiaIds.IsScrollAvailable, UiaIds.IsPassword, UiaIds.RuntimeId };
                if (ids[0] != 30034 || ids[1] != 30019 || ids[2] != 30000)
                    return "FAIL NativeUia: UIA property ID mismatch";
                if (Marshal.SizeOf(typeof(UiaRect)) != 16)
                    return "FAIL NativeUia: UiaRect size != 16";
                return "PASS NativeUia: CUIAutomation8 timeouts=250/600 recovery=1 coalesce=1 Subtree cache verified";
            }, 3000);
            return err ?? "FAIL NativeUia: MTA smoke timed out";
        }
    }
}
