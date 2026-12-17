namespace DLS.Description
{
	// A part that has been placed recently
	public struct RecentPart
	{
		public string Name;
		public int LastUse; // higher means more recent

		public RecentPart(string name, int lastUse)
		{
			Name = name;
			LastUse = lastUse;
		}
	}
}
