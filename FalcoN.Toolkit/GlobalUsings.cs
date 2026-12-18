// A WPF SDK szándékosan kihagyja a System.IO-t az implicit using-ok közül
// (ütközés a System.Windows.Shapes.Path típussal). A projekt nem használ Shapes.Path-ot kódból.
global using System.IO;
