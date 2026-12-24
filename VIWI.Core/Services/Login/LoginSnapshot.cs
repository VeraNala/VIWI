namespace VIWI.Services.Login
{
    public sealed class LoginSnapshot
    {
        public string CharacterName { get; set; } = string.Empty;

        public string HomeWorldName { get; set; } = string.Empty;
        public int HomeDataCenterID { get; set; }
        public string HomeDataCenterName { get; set; } = string.Empty;

        public string CurrentWorldName { get; set; } = string.Empty;
        public int CurrentDataCenterID { get; set; }
        public string CurrentDataCenterName { get; set; } = string.Empty;

        public bool Visiting { get; set; }

        public bool HasMinimumIdentity => !string.IsNullOrWhiteSpace(CharacterName) && !string.IsNullOrWhiteSpace(HomeWorldName) && HomeDataCenterID > 0;

        public LoginSnapshot Copy() => new()
        {
            CharacterName = CharacterName,

            HomeWorldName = HomeWorldName,
            HomeDataCenterID = HomeDataCenterID,
            HomeDataCenterName = HomeDataCenterName,

            CurrentWorldName = CurrentWorldName,
            CurrentDataCenterID = CurrentDataCenterID,
            CurrentDataCenterName = CurrentDataCenterName,

            Visiting = Visiting,
        };

        public override string ToString() => $"{CharacterName}@{HomeWorldName}";
    }
}