namespace DLS.Simulation
{
	// Refers to a part which exists on its own in one version of a circuit, and inside of another chip in the other version.
	// This way, the part can keep its state when parts are turned into a chip (or when a chip is replaced by its parts).
	public readonly struct PartLink
	{
		public readonly int PartID;
		public readonly int ChipID;
		public readonly int InnerID; // of the part inside of the chip

		public PartLink(int partID, int chipID, int innerID)
		{
			PartID = partID;
			ChipID = chipID;
			InnerID = innerID;
		}
	}
}
