namespace HexMap.Enums
{
    public enum HexDirection 
    {
        NorthEast, 
        East, 
        SouthEast, 
        SouthWest, 
        West, 
        NorthWest
    }
    
    public static class HexDirectionExtensions
    {
        public static HexDirection Opposite(this HexDirection direction) =>
            (int)direction < 3 ? (direction + 3) : (direction - 3);

        public static HexDirection Previous(this HexDirection direction) =>
            direction == HexDirection.NorthEast ? HexDirection.NorthWest : (direction - 1);

        public static HexDirection Next(this HexDirection direction) =>
            direction == HexDirection.NorthWest ? HexDirection.NorthEast : (direction + 1);
    }
}
