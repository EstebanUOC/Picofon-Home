namespace Picofon.Components
{
    using UnityEngine;

    /// <summary>
    /// El mapa es un viaje por el espacio: cada pocos niveles se entra en otra
    /// galaxia y en el último se llega a la Tierra. Los juegos enseñan en su cielo
    /// la galaxia en la que está el nivel.
    /// </summary>
    public static class GalaxyJourney
    {
        public const int LevelsPerGalaxy = 3;
        public const int GalaxyCount = 5;

        private static readonly Color32[] ButtonColors =
        {
            new(61, 181, 230, 255),
            new(255, 122, 122, 255),
            new(156, 120, 240, 255),
            new(255, 176, 38, 255),
            new(78, 168, 175, 255),
        };

        /// <summary>Nivel que queda en el centro del mapa (con decimales al deslizar).</summary>
        public static float Position { get; private set; }

        /// <summary>Distancia entre dos niveles, en anchos de pantalla.</summary>
        public static float LevelWidth { get; private set; } = 0.32f;

        /// <summary>Niveles del mapa; 0 mientras no se han cargado.</summary>
        public static int LevelCount { get; private set; }

        /// <summary>Nivel que se está jugando.</summary>
        public static int Level { get; private set; }

        public static bool IsLastLevel => LevelCount > 0 && Level == LevelCount - 1;

        public static int GalaxyOf(int level) => level / LevelsPerGalaxy % GalaxyCount;

        public static Color32 ButtonColor(int level) => ButtonColors[GalaxyOf(level)];

        public static void SetMap(int levelCount)
        {
            LevelCount = levelCount;
        }

        public static void Travel(float position, float levelWidth)
        {
            Position = position;
            LevelWidth = levelWidth;
        }

        public static void Play(int level)
        {
            Level = level;
        }
    }
}
