using ShowUp.Core.Marking;

namespace ShowUp.Core.Messages;

/// <summary>Sent when the pen thickness changes (picked here or brought in by sync); the head redraws its crosses.</summary>
public sealed record PenThicknessChangedMessage(PenThickness Thickness);
