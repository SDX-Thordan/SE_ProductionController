namespace ProductionController.ProductionController.Model
{
    public static class ProductionControllerConstants
    {
        public static class Hashing
        {
            public const long GOLDEN_RATIO_CONSTANT = 0x9E3779B97F4A7C1L;
            public const long INVENTORY_HASH_PRIME_1 = 73856093L;
            public const long INVENTORY_HASH_PRIME_2 = 19349663L;
            public const int STRING_HASH_MULTIPLIER = 31;
            public const int STRING_HASH_SEED = 23;
            public const int HASH_LEFT_SHIFT = 6;
            public const int HASH_RIGHT_SHIFT = 2;
        }

        public static class Capacity
        {
            public const int STRING_BUILDER_UI = 1024;
            public const int STRING_BUILDER_STORAGE = 256;
            public const int QUOTA_ITEMS_INITIAL = 32;
            public const int QUOTA_ERRORS_INITIAL = 8;
            public const int INVENTORY_SCANNER_BLOCKS = 256;
            public const int INVENTORY_SCANNER_ITEMS = 64;
            public const int INVENTORY_TOTALS_CAPACITY = 256;
            public const int ASSEMBLER_POOL_INITIAL = 8;
        }

        public static class Scheduling
        {
            public const int UPDATE_INTERVAL_FRAMES = 100;
            public const int INVENTORY_REFRESH_INTERVAL_FRAMES = 180;
            public const int PRODUCTION_UPDATE_INTERVAL_FRAMES = 360;
            public const int UI_REFRESH_INTERVAL_FRAMES_WHEN_DISABLED = 600;
        }

        public static class Storage
        {
            public const string KEY_AUTOMATIC_PRODUCTION = "AutomaticProduction";
            public const string KEY_FORCE_QUOTA_NOW = "ForceQuotaNow";
            public const string KEY_LAST_FORCE_FRAME = "LastForceFrame";
        }

        public static class Parsing
        {
            public const string QUOTA_SECTION_NAME = "[Quota]";
            public const string MANUAL_IGNORE_TAG = "!Manual";
            public const string OBJECT_BUILDER_PREFIX = "MyObjectBuilder_";
        }

        public static class Network
        {
            public const ushort HANDLER_ID = 51732;
            public const int MAX_PACKET_SIZE_BYTES = 1024;
        }

        public static class UI
        {
            public const int MAX_QUOTA_ERRORS_DISPLAYED = 9;
        }
    }
}