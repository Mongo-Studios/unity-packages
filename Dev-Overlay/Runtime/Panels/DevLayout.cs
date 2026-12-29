using System;
using System.Collections.Generic;

namespace Systems.Dev {
/// <summary>The saved placement of every panel. Panels are listed top to bottom, columns left to right.</summary>
[Serializable]
internal class DevLayout {

    public List<Column> Columns = new();

    [Serializable]
    public class Column {
        public int Zone;
        public List<Panel> Panels = new();
    }

    [Serializable]
    public class Panel {
        public string Category;
        public bool IsPinned;
        public bool IsCollapsed;
        public bool IsHidden;
    }
}
}
