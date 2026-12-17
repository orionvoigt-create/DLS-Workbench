using System;

namespace DLS.Description
{
	// Changes to a chip that haven't been saved by the player yet (see UnsavedWork)
	public class UnsavedWorkDescription
	{
		public string ChipName; // empty if chip has never been saved
		public DateTime Time;
		public ChipDescription Chip;
		public UnsavedWorkDescription[] Others; // in case that multiple chips had unsaved changes (otherwise null)
	}
}
