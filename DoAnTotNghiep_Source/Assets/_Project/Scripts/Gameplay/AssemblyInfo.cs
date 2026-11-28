using System.Runtime.CompilerServices;

// Tầng Gameplay (TDD mục 2). Thứ tự phụ thuộc: Data <- Core <- Gameplay <- Network <- UI.
[assembly: InternalsVisibleTo("MushroomHollow.Tests.EditMode")]
[assembly: InternalsVisibleTo("MushroomHollow.Tests.PlayMode")]
[assembly: InternalsVisibleTo("MushroomHollow.Editor")]
