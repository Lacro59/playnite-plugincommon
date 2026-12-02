using CommonPluginsShared.Interfaces;
using Playnite.SDK;
using Playnite.SDK.Data;
using Playnite.SDK.Models;
using CommonPlayniteShared;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CommonPlayniteShared.Manifests;
using CommonPlayniteShared.Common;
using System.Text.RegularExpressions;
using CommonPluginsShared.Extensions;
using System.Threading.Tasks;
using System.IO.Compression;
using System.Diagnostics;
using Microsoft.Win32;
using Playnite.SDK.Plugins;
using System.Windows;
using System.Globalization;
using System.Text;

namespace CommonPluginsShared
{
    /// <summary>
    /// Provides utility methods for interacting with Playnite plugins, emulators, game sources, and environment variables.
    /// </summary>
    public class PlayniteTools
    {
        private static readonly ILogger Logger = LogManager.GetLogger();

        private static List<Emulator> ListEmulators { get; set; } = null;

        private static HashSet<string> disabledPlugins;
        private static HashSet<string> DisabledPlugins => disabledPlugins ?? (disabledPlugins = GetDisabledPlugins());


        #region External plugin

        /// <summary>
        /// Enum representing known external plugins and libraries.
        /// </summary>
        public enum ExternalPlugin
        {
            None,
            BattleNetLibrary,
            GogLibrary,
            OriginLibrary,
            PSNLibrary,
            SteamLibrary,
            XboxLibrary,
            IndiegalaLibrary,
            AmazonGamesLibrary,
            BethesdaLibrary,
            EpicLibrary,
            HumbleLibrary,
            ItchioLibrary,
            RockstarLibrary,
            TwitchLibrary,
            OculusLibrary,
            RiotLibrary,
            UplayLibrary,

            SuccessStory,
            CheckDlc,

            EmuLibrary,
            LegendaryLibrary,
            GogOssLibrary,
            GameActivity,
            MetadataLocal,
            IsThereAnyDeal,
            CheckLocalizations,
            NintendoLibrary,
            PlayerActivities,

            GameJoltLibrary,

            ScreenshotsVisualizer,
            HowLongToBeat,
            PlayniteAchievements,

            XCloud,

            SystemChecker
        }

        /// <summary>
        /// Dictionary mapping plugin GUIDs to their corresponding ExternalPlugin enum value.
        /// </summary>
        private static readonly Dictionary<Guid, ExternalPlugin> PluginsById = new Dictionary<Guid, ExternalPlugin>
        {
            { new Guid("E3C26A3D-D695-4CB7-A769-5FF7612C7EDD"), ExternalPlugin.BattleNetLibrary },
            { new Guid("AEBE8B7C-6DC3-4A66-AF31-E7375C6B5E9E"), ExternalPlugin.GogLibrary },
            { new Guid("85DD7072-2F20-4E76-A007-41035E390724"), ExternalPlugin.OriginLibrary },
            { new Guid("E4AC81CB-1B1A-4EC9-8639-9A9633989A71"), ExternalPlugin.PSNLibrary },
            { new Guid("CB91DFC9-B977-43BF-8E70-55F46E410FAB"), ExternalPlugin.SteamLibrary },
            { new Guid("7E4FBB5E-2AE3-48D4-8BA0-6B30E7A4E287"), ExternalPlugin.XboxLibrary },
            { new Guid("F7DA6EB0-17D7-497C-92FD-347050914954"), ExternalPlugin.IndiegalaLibrary },
            { new Guid("402674CD-4AF6-4886-B6EC-0E695BFA0688"), ExternalPlugin.AmazonGamesLibrary },
            { new Guid("0E2E793E-E0DD-4447-835C-C44A1FD506EC"), ExternalPlugin.BethesdaLibrary },
            { new Guid("00000002-DBD1-46C6-B5D0-B1BA559D10E4"), ExternalPlugin.EpicLibrary },
            { new Guid("96E8C4BC-EC5C-4C8B-87E7-18EE5A690626"), ExternalPlugin.HumbleLibrary },
            { new Guid("00000001-EBB2-4EEC-ABCB-7C89937A42BB"), ExternalPlugin.ItchioLibrary },
            { new Guid("88409022-088A-4DE8-805A-FDBAC291F00A"), ExternalPlugin.RockstarLibrary },
            { new Guid("E2A7D494-C138-489D-BB3F-1D786BEEB675"), ExternalPlugin.TwitchLibrary },
            { new Guid("C2F038E5-8B92-4877-91F1-DA9094155FC5"), ExternalPlugin.UplayLibrary },
            { new Guid("77346DD6-B0CC-4F7D-80F0-C1D138CCAE58"), ExternalPlugin.OculusLibrary },
            { new Guid("317A5E2E-EAC1-48BC-ADB3-FB9E321AFD3F"), ExternalPlugin.RiotLibrary },
            { new Guid("41E49490-0583-4148-94D2-940C7C74F1D9"), ExternalPlugin.EmuLibrary },
            { new Guid("EAD65C3B-2F8F-4E37-B4E6-B3DE6BE540C6"), ExternalPlugin.LegendaryLibrary },
            { new Guid("03689811-3F33-4DFB-A121-2EE168FB9A5C"), ExternalPlugin.GogOssLibrary },

            { new Guid("CEBE6D32-8C46-4459-B993-5A5189D60788"), ExternalPlugin.SuccessStory },
            { new Guid("BF78D9AF-6E79-4C73-ACA6-C23A11A485AE"), ExternalPlugin.CheckDlc },
            { new Guid("AFBB1A0D-04A1-4D0C-9AFA-C6E42CA855B4"), ExternalPlugin.GameActivity },
            { new Guid("FFB390B2-758F-40AC-9B20-9BE08FD05A65"), ExternalPlugin.MetadataLocal },
            { new Guid("7D5CBEE9-3C86-4389-AC7B-9ABE3DA4C9CD"), ExternalPlugin.IsThereAnyDeal },
            { new Guid("7CE83CFE-7894-4AD9-957D-7249C0FB3E7D"), ExternalPlugin.CheckLocalizations },
            { new Guid("E4AC81CB-1B1A-4EC9-8639-9A9633989A72"), ExternalPlugin.NintendoLibrary },
            { new Guid("3DBE2EE4-D6C9-4C09-B377-7A086369603E"), ExternalPlugin.PlayerActivities },

            { new Guid("555D58FD-A000-401B-972C-9230BED81AED"), ExternalPlugin.GameJoltLibrary },

            { new Guid("C6C8276F-91BF-48E5-A1D1-4BEE0B493488"), ExternalPlugin.ScreenshotsVisualizer },
            { new Guid("E08CD51F-9C9A-4EE3-A094-FDE03B55492F"), ExternalPlugin.HowLongToBeat },
            { new Guid("E6AAD2C9-6E06-4D8D-AC55-AC3B252B5F7B"), ExternalPlugin.PlayniteAchievements },

            { new Guid("5BEFAF7A-A0AF-4CE2-992C-BC048D94E71B"), ExternalPlugin.XCloud },

            { new Guid("E248B230-6EDF-41EA-A3C3-7861FA267263"), ExternalPlugin.SystemChecker }
        };

        /// <summary>
        /// Gets the ExternalPlugin type for a given plugin GUID.
        /// </summary>
        /// <param name="pluginId">The plugin GUID.</param>
        /// <returns>The corresponding ExternalPlugin enum value.</returns>
        public static ExternalPlugin GetPluginType(Guid pluginId)
        {
            _ = PluginsById.TryGetValue(pluginId, out ExternalPlugin pluginSource);
            return pluginSource;
        }

        /// <summary>
        /// Gets the GUID for a given ExternalPlugin enum value.
        /// </summary>
        /// <param name="externalPlugin">The ExternalPlugin value.</param>
        /// <returns>The corresponding plugin GUID.</returns>
        public static Guid GetPluginId(ExternalPlugin externalPlugin)
        {
            return PluginsById.FirstOrDefault(x => x.Value == externalPlugin).Key;
        }

        /// <summary>
        /// Retrieves the set of disabled plugin names from Playnite's configuration.
        /// </summary>
        /// <returns>A HashSet of disabled plugin names.</returns>
        private static HashSet<string> GetDisabledPlugins()
        {
            try
            {
                string FileConfig = PlaynitePaths.ConfigFilePath;
                if (File.Exists(FileConfig))
                {
                    dynamic playniteConfig = Serialization.FromJsonFile<dynamic>(FileConfig);
                    dynamic disabledPlugins = playniteConfig.DisabledPlugins;
                    HashSet<string> output = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (disabledPlugins != null)
                    {
                        foreach (dynamic pluginName in disabledPlugins)
                        {
                            _ = output.Add(pluginName.ToString());
                        }
                    }
                    return output;
                }
                else
                {
                    Logger.Warn($"File not found {FileConfig}");
                    return new HashSet<string>();
                }
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false);
                return null;
            }
        }

        /// <summary>
        /// Checks if a Playnite plugin is enabled by its GUID.
        /// </summary>
        /// <param name="id">The plugin GUID.</param>
        /// <returns>True if the plugin is enabled, otherwise false.</returns>
        public static bool IsEnabledPlaynitePlugin(Guid id)
        {
            try
            {
                Plugin Plugin = API.Instance?.Addons?.Plugins?.FirstOrDefault(p => p.Id == id) ?? null;
                return Plugin != null;
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false);
            }

            return false;
        }

        #endregion

        #region Emulators

        /// <summary>
        /// Gets the list of configured emulators from the Playnite database.
        /// </summary>
        /// <returns>List of Emulator objects.</returns>
        public static List<Emulator> GetListEmulators()
        {
            if (ListEmulators == null)
            {
                ListEmulators = new List<Emulator>();
                foreach (Emulator item in API.Instance.Database.Emulators)
                {
                    ListEmulators.Add(item);
                }
            }

            return ListEmulators;
        }

        /// <summary>
        /// Gets the emulator associated with a given game, if any.
        /// </summary>
        /// <param name="game">The game object.</param>
        /// <returns>The associated Emulator, or null if none.</returns>
        public static Emulator GetGameEmulator(Game game)
        {
            if (!game.GameActions.HasItems())
            {
                return null;
            }

            foreach (GameAction gameAction in game.GameActions)
            {
                if (gameAction.Type != GameActionType.Emulator)
                {
                    continue;
                }

                Emulator emulator = API.Instance.Database.Emulators[gameAction.EmulatorId];
                if (emulator != null)
                {
                    return emulator;
                }
            }

            return null;
        }

        /// <summary>
        /// Checks if a game (by ID) uses an emulator.
        /// </summary>
        /// <param name="id">The game GUID.</param>
        /// <returns>True if the game is emulated, otherwise false.</returns>
        public static bool IsGameEmulated(Guid id)
        {
            Game game = API.Instance.Database.Games.Get(id);
            return IsGameEmulated(game);
        }

        /// <summary>
        /// Checks if a game uses an emulator.
        /// </summary>
        /// <param name="game">The game object.</param>
        /// <returns>True if the game is emulated, otherwise false.</returns>
        // TODO can be better
        public static bool IsGameEmulated(Game game)
        {
            if (game?.GameActions == null)
            {
                return false;
            }

            List<Emulator> ListEmulators = GetListEmulators();
            return game.GameActions.Where(x => x.IsPlayAction && ListEmulators.Any(y => y.Id == x?.EmulatorId)).Count() > 0;
        }

		/// <summary>
		/// Returns the exclusion reason when a game fails library filters, or <c>null</c> when the game is included.
		/// </summary>
		public static string GetLibraryFilterExclusionReason(Game game, IPluginSettings settings, bool includeHidden = false)
		{
			if (game == null)
			{
				return "game is null";
			}

			if (settings == null)
			{
				return "settings is null";
			}

			if (!includeHidden && game.Hidden)
			{
				return "hidden";
			}

			if (!settings.IncludeEmulatedGames && IsGameEmulated(game))
			{
				return "emulated";
			}

			if (!IsSourceEnabledForLibrary(game, settings))
			{
				return "source";
			}

			return null;
		}

		/// <summary>
		/// Returns <c>true</c> when the game source passes the configured source filter.
		/// </summary>
		public static bool IsSourceEnabledForLibrary(Game game, IPluginSettings settings)
		{
			if (settings == null)
			{
				return true;
			}

			string sourceName = GetSourceName(game);

			switch (settings.LibrarySourceFilterMode)
			{
				case SourceFilterMode.Whitelist:
					if (settings.EnabledSources == null || settings.EnabledSources.Count == 0)
					{
						return false;
					}

					return settings.EnabledSources.Any(enabled => SourceNamesMatch(sourceName, enabled));

				case SourceFilterMode.Blacklist:
					if (settings.ExcludedSources == null || settings.ExcludedSources.Count == 0)
					{
						return true;
					}

					return !settings.ExcludedSources.Any(excluded => SourceNamesMatch(sourceName, excluded));

				case SourceFilterMode.All:
				default:
					return true;
			}
		}

		/// <summary>
		/// Returns a short description of the active source filter for logging.
		/// </summary>
		public static string FormatSourceFilterForLog(IPluginSettings settings)
		{
			if (settings == null)
			{
				return "All";
			}

			switch (settings.LibrarySourceFilterMode)
			{
				case SourceFilterMode.Whitelist:
					return settings.EnabledSources == null || settings.EnabledSources.Count == 0
						? "Whitelist=[]"
						: string.Format("Whitelist=[{0}]", string.Join(", ", settings.EnabledSources));

				case SourceFilterMode.Blacklist:
					return settings.ExcludedSources == null || settings.ExcludedSources.Count == 0
						? "Blacklist=[]"
						: string.Format("Blacklist=[{0}]", string.Join(", ", settings.ExcludedSources));

				case SourceFilterMode.All:
				default:
					return "All";
			}
		}

		/// <summary>
		/// Compares a game source name against a filter entry (case-insensitive, partial match).
		/// </summary>
		public static bool SourceNamesMatch(string sourceName, string enabledSource)
		{
			if (sourceName.IsNullOrEmpty() || enabledSource.IsNullOrEmpty())
			{
				return false;
			}

			return sourceName.Equals(enabledSource, StringComparison.OrdinalIgnoreCase)
				|| sourceName.IndexOf(enabledSource, StringComparison.OrdinalIgnoreCase) >= 0
				|| enabledSource.IndexOf(sourceName, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		/// <summary>
		/// Returns a human-readable exclusion detail for logging.
		/// </summary>
		public static string GetLibraryFilterExclusionDetail(Game game, string reason)
		{
			if (reason == "source")
			{
				return string.Format("source ({0})", GetSourceName(game));
			}

			return reason;
		}

		/// <summary>
		/// Determines whether a game should be included in plugin library operations
		/// based on the configured library filters.
		/// </summary>
		/// <param name="game">The game to evaluate.</param>
		/// <param name="settings">Plugin settings containing library filter options.</param>
		/// <param name="includeHidden">When <c>false</c>, hidden games are excluded.</param>
		/// <returns><c>true</c> if the game passes all active filters; otherwise <c>false</c>.</returns>
		public static bool ShouldIncludeLibraryGame(Game game, IPluginSettings settings, bool includeHidden = false)
		{
			return GetLibraryFilterExclusionReason(game, settings, includeHidden) == null;
		}

		/// <summary>
		/// Filters a game collection using <see cref="ShouldIncludeLibraryGame"/>.
		/// </summary>
		/// <param name="games">Games to filter.</param>
		/// <param name="settings">Plugin settings containing library filter options.</param>
		/// <param name="includeHidden">When <c>false</c>, hidden games are excluded.</param>
		/// <returns>Games that pass all active library filters.</returns>
		public static IEnumerable<Game> FilterLibraryGames(IEnumerable<Game> games, IPluginSettings settings, bool includeHidden = false)
		{
			if (games == null || settings == null)
			{
				return Enumerable.Empty<Game>();
			}

			List<Game> input = games as List<Game> ?? games.ToList();
			List<Game> included = new List<Game>(input.Count);
			int excludedHidden = 0;
			int excludedEmulated = 0;
			int excludedSource = 0;

			foreach (Game game in input)
			{
				string reason = GetLibraryFilterExclusionReason(game, settings, includeHidden);
				if (reason == null)
				{
					included.Add(game);
					continue;
				}

				if (reason == "hidden")
				{
					excludedHidden++;
				}
				else if (reason == "emulated")
				{
					excludedEmulated++;
				}
				else if (reason == "source")
				{
					excludedSource++;
				}
			}

			LogLibraryFilterSummary("FilterLibraryGames", input.Count, included.Count, settings, excludedEmulated, excludedHidden, excludedSource);

			return included;
		}

		/// <summary>
		/// Logs a single-game library filter exclusion for diagnostic purposes.
		/// </summary>
		public static void LogLibraryFilterExclusion(string context, Game game, string reason)
		{
			Common.LogDebug(string.Format(
				"[LibraryFilter] {0}: excluded '{1}' ({2}) — reason={3}",
				context,
				game?.Name ?? "?",
				game?.Id,
				GetLibraryFilterExclusionDetail(game, reason) ?? "unknown"));
		}

		/// <summary>
		/// Logs batch library filter results when at least one game was excluded.
		/// </summary>
		public static void LogLibraryFilterSummary(string context, int beforeCount, int afterCount, IPluginSettings settings, int excludedEmulated, int excludedHidden, int excludedSource = 0)
		{
			if (beforeCount == afterCount)
			{
				return;
			}

			Common.LogDebug(string.Format(
				"[LibraryFilter] {0}: {1} -> {2} games (IncludeEmulatedGames={3}, SourceFilter={4}, excluded emulated={5}, excluded hidden={6}, excluded source={7})",
				context,
				beforeCount,
				afterCount,
				settings?.IncludeEmulatedGames ?? true,
				FormatSourceFilterForLog(settings),
				excludedEmulated,
				excludedHidden,
				excludedSource));
		}

		/// <summary>
		/// Checks if a game uses the RPCS3 emulator.
		/// </summary>
		/// <param name="game">The game object.</param>
		/// <returns>True if the game uses RPCS3, otherwise false.</returns>
		public static bool GameUseRpcs3(Game game)
		{
			return GameUsesEmulator(game, "rpcs3");
		}

		/// <summary>
		/// Checks if a game uses the ShadPS4 emulator.
		/// </summary>
		/// <param name="game">The game object.</param>
		/// <returns>True if the game uses ShadPS4, otherwise false.</returns>
		public static bool GameUseShadPS4(Game game)
		{
			return GameUsesEmulator(game, "shadps4");
		}

		/// <summary>
		/// Checks if a game uses the Xenia (Xbox 360) emulator.
		/// </summary>
		/// <param name="game">The game object.</param>
		/// <returns>True if the game uses Xenia, otherwise false.</returns>
		public static bool GameUseXbox360(Game game)
		{
			return GameUsesEmulator(game, "xenia");
		}

		/// <summary>
		/// Checks if a game uses the ScummVM emulator.
		/// </summary>
		/// <param name="game">The game object.</param>
		/// <returns>True if the game uses ScummVM, otherwise false.</returns>
		public static bool GameUseScummVM(Game game)
		{
			return GameUsesEmulator(game, "ScummVM");
		}

		/// <summary>
		/// Checks if a game uses the RetroArch emulator.
		/// </summary>
		/// <param name="game">The game object.</param>
		/// <returns>True if the game uses RetroArch, otherwise false.</returns>
		public static bool GameUseRetroArch(Game game)
		{
			return GameUsesEmulator(game, "RetroArch");
		}

		/// <summary>
		/// Checks if a game uses a specific emulator by name.
		/// </summary>
		/// <param name="game">The game object.</param>
		/// <param name="emulatorName">The emulator name to search for.</param>
		/// <returns>True if the game uses the specified emulator, otherwise false.</returns>
		private static bool GameUsesEmulator(Game game, string emulatorName)
		{
			if (game?.GameActions == null)
			{
				return false;
			}

			var emulators = API.Instance.Database.Emulators;
			if (emulators == null)
			{
				return false;
			}

			foreach (GameAction action in game.GameActions)
			{
				if (action?.EmulatorId == null)
				{
					continue;
				}

				Emulator emulator = emulators.FirstOrDefault(e => e.Id == action.EmulatorId);
				if (emulator == null)
				{
					Logger.Warn($"No emulator found for {game.Name}");
					continue;
				}

				if (EmulatorMatchesName(emulator, emulatorName))
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Checks if an emulator matches a given name in its BuiltInConfigId, Name, or InstallDir.
		/// </summary>
		/// <param name="emulator">The emulator to check.</param>
		/// <param name="name">The name to search for.</param>
		/// <returns>True if a match is found, otherwise false.</returns>
		private static bool EmulatorMatchesName(Emulator emulator, string name)
		{
			return (emulator.BuiltInConfigId != null &&
					emulator.BuiltInConfigId.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) ||
				   (emulator.Name != null &&
					emulator.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) ||
				   (emulator.InstallDir != null &&
					emulator.InstallDir.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
		}

		#endregion


		/// <summary>
		/// Gets a file path from the plugin's cache directory, optionally downloading it if missing.
		/// </summary>
		/// <param name="fileName">The file name.</param>
		/// <param name="pluginName">The plugin name.</param>
		/// <param name="options">Optional parameters for downloading if missing.</param>
		/// <returns>The full path to the cached file, or empty string if not found.</returns>
		public static string GetCacheFile(string fileName, string pluginName, dynamic options = null)
        {
            pluginName = pluginName.ToLower();
            fileName = CommonPlayniteShared.Common.Paths.GetSafePathName(fileName);

            try
            {
                if (!Directory.Exists(Path.Combine(PlaynitePaths.DataCachePath, pluginName)))
                {
                    _ = Directory.CreateDirectory(Path.Combine(PlaynitePaths.DataCachePath, pluginName));
                }

                string PathImageFileName = Path.Combine(PlaynitePaths.DataCachePath, pluginName, fileName);

                if (File.Exists(PathImageFileName))
                {
                    return PathImageFileName;
                }
                else
                {
                    if (!fileName.IsNullOrEmpty() && options?.CachedFileIfMissing ?? false)
                    {
                        _ = Task.Run(() =>
                        {
                            Common.LogDebug($"DownloadFileImage is missing - {fileName}");
                            Web.DownloadFileImage(fileName, options.Url, PlaynitePaths.DataCachePath, pluginName).GetAwaiter().GetResult();
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, $"Error on GetCacheFile({fileName})");
            }

            return string.Empty;
        }


        #region Game informations

        /// <summary>
        /// Gets the normalized source name for a game by its GUID.
        /// </summary>
        /// <param name="id">The game GUID.</param>
        /// <returns>The normalized source name.</returns>
        public static string GetSourceName(Guid id)
        {
            Game game = API.Instance.Database.Games.Get(id);
            return game == null ? "Playnite" : GetSourceName(game);
        }

        /// <summary>
        /// Gets the normalized source name for a game.
        /// </summary>
        /// <param name="game">The game object.</param>
        /// <returns>The normalized source name.</returns>
        public static string GetSourceName(Game game)
        {
            string SourceName = "Playnite";
            try
            {
                if (game == null)
                {
                    return SourceName;
                }

                if (game.PluginId != null)
                {
                    SourceName = GetSourceByPluginId(game.PluginId);
                }

                if (!SourceName.IsNullOrEmpty())
                {
                    return SourceName;
                }

                if (IsGameEmulated(game))
                {
                    SourceName = "RetroAchievements";
                    if (GameUseRpcs3(game))
                    {
                        SourceName = "Rpcs3";
                    }
                }
                else if (API.Instance.Database.Sources.Get(game.SourceId)?.Name.IsEqual("Xbox Game Pass") ?? false)
                {
                    SourceName = "Xbox";
                }
                else if (game.SourceId != null && game.SourceId != default)
                {
                    SourceName = API.Instance.Database.Sources.Get(game.SourceId)?.Name;
                }
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false, $"Error on GetSourceName({game.Name})");
            }

            return !SourceName.IsNullOrEmpty() ? SourceName : "Playnite";

        }

        /// <summary>
        /// Gets the source name or platform name for emulated games.
        /// </summary>
        /// <param name="game">The game object.</param>
        /// <returns>The source or platform name.</returns>
        public static string GetSourceNameOrPlatformForEmulated(Game game)
        {
            string sourceName = GetSourceName(game);
            if (IsGameEmulated(game))
            {
                string platormName = game.Platforms?.FirstOrDefault().Name;
                sourceName = platormName.IsNullOrEmpty() ? sourceName : platormName;
            }
            return sourceName;
        }

        /// <summary>
        /// Gets the source name by plugin GUID.
        /// </summary>
        /// <param name="pluginId">The plugin GUID.</param>
        /// <returns>The source name, or empty string if not found.</returns>
        public static string GetSourceByPluginId(Guid pluginId)
        {
            _ = PluginsById.TryGetValue(pluginId, out ExternalPlugin PluginSource);
            switch (PluginSource)
            {
                case ExternalPlugin.AmazonGamesLibrary:
                    return "Amazon Games";
                case ExternalPlugin.BattleNetLibrary:
                    return "Battle.NET";
                case ExternalPlugin.BethesdaLibrary:
                    return "Bethesda";
                case ExternalPlugin.EpicLibrary:
                case ExternalPlugin.LegendaryLibrary:
                    return "Epic";
                case ExternalPlugin.GogLibrary:
                    return "GOG";
                case ExternalPlugin.HumbleLibrary:
                    return "Humble";
                case ExternalPlugin.ItchioLibrary:
                    return "itch.io";
                case ExternalPlugin.OriginLibrary:
                    return "EA app";
                case ExternalPlugin.SteamLibrary:
                    return "Steam";
                case ExternalPlugin.TwitchLibrary:
                    return "Twitch";
                case ExternalPlugin.UplayLibrary:
                    return "Ubisoft Connect";
                case ExternalPlugin.XboxLibrary:
                    return "Xbox";
                case ExternalPlugin.PSNLibrary:
                    return "Playstation";
                case ExternalPlugin.IndiegalaLibrary:
                    return "Indiegala";
                case ExternalPlugin.RockstarLibrary:
                    return "Rockstar";
                case ExternalPlugin.OculusLibrary:
                    return "Oculus";
                case ExternalPlugin.RiotLibrary:
                    return "Riot Games";

                case ExternalPlugin.EmuLibrary:
                    return "EmuLibrary";

                case ExternalPlugin.None:
                case ExternalPlugin.SuccessStory:
                case ExternalPlugin.CheckDlc:
                case ExternalPlugin.PlayniteAchievements:

                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// Gets the source name by source ID or platform IDs.
        /// </summary>
        /// <param name="sourceId">The source GUID.</param>
        /// <param name="platformsIds">List of platform GUIDs.</param>
        /// <returns>The source or platform name.</returns>
        public static string GetSourceBySourceIdOrPlatformId(Guid sourceId, List<Guid> platformsIds)
        {
            string sourceName = "Playnite";

            if (sourceId != default)
            {
                try
                {
                    GameSource Source = API.Instance.Database.Sources.Get(sourceId);
                    if (Source == null)
                    {
                        Logger.Warn($"SourceName not found for {sourceId}");
                        return "Playnite";
                    }
                    return Source.Name;
                }
                catch (Exception ex)
                {
                    Common.LogError(ex, false, $"SourceId: {sourceId}");
                    return "Playnite";
                }
            }

            if (platformsIds == null)
            {
                Logger.Warn($"No PlatformsIds for {Serialization.ToJson(platformsIds)}");
                return sourceName;
            }

            foreach (Guid PlatformID in platformsIds)
            {
                if (PlatformID != default)
                {
                    Platform platform = API.Instance.Database.Platforms.Get(PlatformID);
                    if (platform != null)
                    {
                        switch (platform.Name.ToLower())
                        {
                            case "pc":
                            case "pc (windows)":
                            case "pc (mac)":
                            case "pc (linux)":
                                return "Playnite";

                            default:
                                return platform.Name;
                        }
                    }
                }
            }

            return sourceName;
        }

        /// <summary>
        /// Gets the icon path for a platform, if defined.
        /// </summary>
        /// <param name="platformName">The platform name.</param>
        /// <returns>The full path to the platform icon, or empty string if not found.</returns>
        public static string GetPlatformIcon(string platformName)
        {
            Platform PlatformFound = API.Instance.Database.Platforms?.Where(x => x.Name.IsEqual(platformName)).FirstOrDefault();
            return (PlatformFound?.Icon).IsNullOrEmpty()
                ? string.Empty
                : API.Instance.Database.GetFullFilePath(PlatformFound.Icon);
        }

        private static Regex NonWordCharactersAndTrimmableWhitespace = new Regex(@"(?<start>^[\W_]+)|(?<end>[\W_]+$)|(?<middle>[\W_]+)", RegexOptions.Compiled);
        private static Regex EditionInGameName = new Regex(@"\b(goty|game of the year|standard|deluxe|definitive|ultimate|platinum|gold|extended|complete|special|anniversary|enhanced)( edition)?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Removes all non-letter and non-number characters from a string, removes diacritics, and converts to lowercase.
        /// Optionally removes edition keywords (e.g., "Game of the Year").
        /// </summary>
        /// <param name="name">The game name.</param>
        /// <param name="removeEditions">Whether to remove edition keywords.</param>
        /// <param name="removeROM"></param>
        /// <returns>The normalized game name.</returns>
        public static string NormalizeGameName(string name, bool removeEditions = false, bool removeROM = false)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            try
            {
                // Remove common trademark and copyright symbols that often break matching
                string result = name.Replace("™", string.Empty)
                                    .Replace("®", string.Empty)
                                    .Replace("©", string.Empty)
                                    .Replace("℠", string.Empty)
                                    .Replace("™\uFE0F", string.Empty) // emoji-variant
                                    .Trim();

                // Normalize diacritics
                string formD = result.Normalize(NormalizationForm.FormD);
                var sb = new System.Text.StringBuilder(formD?.Length ?? 0);
                foreach (char ch in formD)
                {
                    var uc = CharUnicodeInfo.GetUnicodeCategory(ch);
                    if (uc != UnicodeCategory.NonSpacingMark)
                    {
                        sb.Append(ch);
                    }
                }
                result = sb.ToString();

                // Lowercase for consistent comparisons
                result = result.ToLowerInvariant();

                // Replace any non-letter/number characters with a single space
                result = Regex.Replace(result, "[^\\p{L}\\p{Nd}]+", " ").Trim();

                // Optionally remove edition suffixes (e.g. "Deluxe Edition", "Game of the Year", etc.)
                if (removeEditions)
                {
                    try
                    {
                        result = EditionInGameName.Replace(result, "").Trim();
                    }
                    catch (Exception ex)
                    {
                        // Log the exception to aid debugging unexpected patterns during normalization
                        Logger.Warn($"NormalizeGameName: failed to remove edition tokens from '{name}' - {ex.Message}");
                    }
                }

                // Optionally remove ROM/file tokens
                if (removeROM)
                {
                    result = Regex.Replace(result, "\\b(iso|bin|cue|rom|zip|7z)\\b", "", RegexOptions.IgnoreCase).Trim();
                    result = Regex.Replace(result, "\\s+", " ").Trim();
                }

                // Final whitespace normalization
                result = Regex.Replace(result, "\\s+", " ").Trim();

                return result;
            }
            catch (Exception ex)
            {
                // Log exception so failures in normalization are visible
                Common.LogError(ex, false, $"NormalizeGameName failed for '{name}'");
                // Fallback: return trimmed lower-case original
                return name?.Trim().ToLowerInvariant() ?? string.Empty;
            }
        }

        /// <summary>
        /// Extracts the base game name from a ROM filename or title by removing trailing metadata enclosed in
        /// parentheses or square brackets (for example "Super Mario World (USA)", "Sonic [Proto]").
        /// The method matches characters from the start of the input up to the first '(' or '[' and trims the result.
        /// </summary>
        /// <param name="input">ROM filename or title to parse (can include extension and metadata).</param>
        /// <returns>
        /// The trimmed game name without trailing parenthetical or bracketed annotations.
        /// If no separator is found, the original input is returned.
        /// </returns>
        public static string ExtractGameNameFromROM(string input)
        {
            Match match = Regex.Match(input, @"^([^([]+)");
            if (match.Success)
            {
                return match.Groups[1].Value.Trim();
            }
            return input;
        }

        /// <summary>
        /// Removes edition keywords from a game name and converts to lowercase.
        /// </summary>
        /// <param name="name">The game name.</param>
        /// <returns>The name without edition keywords.</returns>
        public static string RemoveGameEdition(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            string newName = name;
            newName = newName.Replace(" (CD)", string.Empty);
            newName = EditionInGameName.Replace(newName, string.Empty);

            return newName.ToLowerInvariant();
        }

        #endregion


        /// <summary>
        /// Sets the current Playnite theme information, falling back to default if necessary.
        /// </summary>
        public static void SetThemeInformation()
        {
            string defaultThemeName = "Default";
            ThemeManifest defaultTheme = new ThemeManifest()
            {
                DirectoryName = defaultThemeName,
                DirectoryPath = Path.Combine(PlaynitePaths.ThemesProgramPath, ThemeManager.GetThemeRootDir(ApplicationMode.Desktop), defaultThemeName),
                Name = defaultThemeName
            };
            ThemeManager.SetDefaultTheme(defaultTheme);

            ThemeManifest customTheme = null;
            string theme = API.Instance.ApplicationSettings.DesktopTheme;
            if (theme != ThemeManager.DefaultTheme.Name)
            {
                customTheme = ThemeManager.GetAvailableThemes(ApplicationMode.Desktop).FirstOrDefault(a => a.Id == theme);
                if (customTheme == null)
                {
                    ThemeManager.SetCurrentTheme(defaultTheme);
                }
                else
                {
                    ThemeManager.SetCurrentTheme(customTheme);
                }
            }
        }


        /// <summary>
        /// Replaces Playnite and Windows environment variables in a string, without store-specific variables.
        /// </summary>
        /// <param name="game">The game object.</param>
        /// <param name="inputString">The input string containing variables.</param>
        /// <param name="fixSeparators">Whether to fix path separators.</param>
        /// <returns>The expanded string.</returns>
        public static string StringExpandWithoutStore(Game game, string inputString, bool fixSeparators = false)
        {
            if (string.IsNullOrEmpty(inputString) || !inputString.Contains('{'))
            {
                return inputString;
            }

            string result = inputString;

            // Playnite variables
            if (game == null)
            {
                game = new Game();
            }
            result = API.Instance.ExpandGameVariables(game, inputString);


            // Dropbox
            if (result.Contains("{Dropbox"))
            {
                string DropboxInfoFile = Path.Combine(Environment.GetEnvironmentVariable("AppData"), "..", "Local", "Dropbox", "info.json");
                if (File.Exists(DropboxInfoFile))
                {
                    dynamic DropboxInfo = Serialization.FromJsonFile<dynamic>(DropboxInfoFile);
                    result = result.Replace("{DropboxFolder}", ((dynamic)DropboxInfo["personal"]["path"]).Value);
                }
            }

            // OneDrive
            if (result.Contains("{OneDrive"))
            {
                result = result.Replace("{OneDriveFolder}", GetOneDriveInstallationPath());
            }

            //RetroArchScreenshotsDir
            if (result.Contains("{RetroArchScreenshotsDir"))
            {
                string RetroarchScreenshots = string.Empty;
                Emulator emulator = API.Instance.Database.Emulators.FirstOrDefault(x => x.Name.Contains("RetroArch", StringComparison.OrdinalIgnoreCase));
                if (emulator != null)
                {
                    string cfg = Path.Combine(emulator.InstallDir, "retroarch.cfg");
                    if (File.Exists(cfg))
                    {
                        string line = string.Empty;
                        string Name = string.Empty;
                        StreamReader file = new StreamReader(cfg);
                        while ((line = file.ReadLine()) != null)
                        {
                            if (line.Contains("screenshot_directory", StringComparison.OrdinalIgnoreCase))
                            {
                                RetroarchScreenshots = line.Replace("screenshot_directory = ", string.Empty)
                                                            .Replace("\"", string.Empty)
                                                            .Trim();

                                if (RetroarchScreenshots.StartsWith(":"))
                                {
                                    RetroarchScreenshots = RetroarchScreenshots.Replace(":", emulator.InstallDir);
                                }
                            }
                        }
                        file.Close();
                    }
                }

                result = result.Replace("{RetroArchScreenshotsDir}", RetroarchScreenshots);
            }


            // Windows variables
            result = result.Replace("{WinDir}", Environment.GetEnvironmentVariable("WinDir"));
            result = result.Replace("{AllUsersProfile}", Environment.GetEnvironmentVariable("AllUsersProfile"));
            result = result.Replace("{AppData}", Environment.GetEnvironmentVariable("AppData"));
            result = result.Replace("{HomePath}", Environment.GetEnvironmentVariable("HomePath"));
            result = result.Replace("{UserName}", Environment.GetEnvironmentVariable("UserName"));
            result = result.Replace("{ComputerName}", Environment.GetEnvironmentVariable("ComputerName"));
            result = result.Replace("{UserProfile}", Environment.GetEnvironmentVariable("UserProfile"));
            result = result.Replace("{HomeDrive}", Environment.GetEnvironmentVariable("HomeDrive"));
            result = result.Replace("{SystemDrive}", Environment.GetEnvironmentVariable("SystemDrive"));
            result = result.Replace("{SystemRoot}", Environment.GetEnvironmentVariable("SystemRoot"));
            result = result.Replace("{Public}", Environment.GetEnvironmentVariable("Public"));
            result = result.Replace("{ProgramFiles}", Environment.GetEnvironmentVariable("ProgramFiles"));
            result = result.Replace("{CommonProgramFiles}", Environment.GetEnvironmentVariable("CommonProgramFiles"));
            result = result.Replace("{CommonProgramFiles(x86)}", Environment.GetEnvironmentVariable("CommonProgramFiles(x86)"));
            result = result.Replace("{CommonProgramW6432}", Environment.GetEnvironmentVariable("CommonProgramW6432"));
            result = result.Replace("{ProgramFiles(x86)}", Environment.GetEnvironmentVariable("ProgramFiles(x86)"));


            return fixSeparators ? CommonPlayniteShared.Common.Paths.FixSeparators(result) : result;
        }

        /// <summary>
        /// Converts absolute paths to relative paths using known environment variables and cloud folders.
        /// </summary>
        /// <param name="game">The game object.</param>
        /// <param name="inputString">The input path string.</param>
        /// <returns>The relative path string.</returns>
        public static string PathToRelativeWithoutStores(Game game, string inputString)
        {
            if (string.IsNullOrEmpty(inputString))
            {
                return inputString;
            }

            string result = inputString;


            string DropboxFolder = StringExpandWithoutStore(game, "{DropboxFolder}");
            if (!DropboxFolder.IsNullOrEmpty())
            {
                result = result.Replace(DropboxFolder, "{DropboxFolder}");
            }

            string OneDriveFolder = StringExpandWithoutStore(game, "{OneDriveFolder}");
            if (!OneDriveFolder.IsNullOrEmpty())
            {
                result = result.Replace(OneDriveFolder, "{OneDriveFolder}");
            }

            string RetroArchScreenshotsDir = StringExpandWithoutStore(game, "{RetroArchScreenshotsDir}");
            if (!RetroArchScreenshotsDir.IsNullOrEmpty())
            {
                result = result.Replace(RetroArchScreenshotsDir, "{RetroArchScreenshotsDir}");
            }


            string AppData = StringExpandWithoutStore(game, "{AppData}");
            result = result.Replace(AppData, "{AppData}");

            string AllUsersProfile = StringExpandWithoutStore(game, "{AllUsersProfile}");
            result = result.Replace(AllUsersProfile, "{AllUsersProfile}");

            string CommonProgramFiles = StringExpandWithoutStore(game, "{CommonProgramFiles}");
            result = result.Replace(CommonProgramFiles, "{CommonProgramFiles}");

            string CommonProgramFiles_x86 = StringExpandWithoutStore(game, "{CommonProgramFiles(x86)}");
            result = result.Replace(CommonProgramFiles_x86, "{CommonProgramFiles(x86)}");

            string CommonProgramW6432 = StringExpandWithoutStore(game, "{CommonProgramW6432}");
            result = result.Replace(CommonProgramW6432, "{CommonProgramW6432}");

            string ProgramFiles = StringExpandWithoutStore(game, "{ProgramFiles}");
            result = result.Replace(ProgramFiles, "{ProgramFiles}");

            string ProgramFiles_x86 = StringExpandWithoutStore(game, "{ProgramFiles(x86)}");
            result = result.Replace(ProgramFiles_x86, "{ProgramFiles(x86)}");

            string Public = StringExpandWithoutStore(game, "{Public}");
            result = result.Replace(Public, "{Public}");

            string WinDir = StringExpandWithoutStore(game, "{WinDir}");
            result = result.Replace(WinDir, "{WinDir}");

            string UserProfile = StringExpandWithoutStore(game, "{UserProfile}");
            result = result.Replace(UserProfile, "{UserProfile}");

            string SystemRoot = StringExpandWithoutStore(game, "{SystemRoot}");
            result = result.Replace(SystemRoot, "{SystemRoot}");

            string HomePath = StringExpandWithoutStore(game, "{HomePath}");
            result = result.Replace(HomePath, "{HomePath}");

            string SystemDrive = StringExpandWithoutStore(game, "{SystemDrive}");
            result = result.Replace(SystemDrive, "{SystemDrive}");

            string HomeDrive = StringExpandWithoutStore(game, "{HomeDrive}");
            result = result.Replace(HomeDrive, "{HomeDrive}");

            string UserName = StringExpandWithoutStore(game, "{UserName}");
            result = result.Replace(UserName, "{UserName}");

            string ComputerName = StringExpandWithoutStore(game, "{ComputerName}");
            result = result.Replace(ComputerName, "{ComputerName}");

            return result;
        }

        /// <summary>
        /// Gets the OneDrive installation path from the Windows registry.
        /// </summary>
        /// <returns>The OneDrive folder path, or empty string if not found.</returns>
        private static string GetOneDriveInstallationPath()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive"))
            {
                if (key?.GetValueNames().Contains("UserFolder") == true)
                {
                    return key.GetValue("UserFolder")?.ToString().Replace('/', '\\') ?? string.Empty;
                }
            }

            return string.Empty;
        }


        /// <summary>
        /// Creates a ZIP archive of Playnite log files for a given plugin and opens the cache directory.
        /// Inaccessible logs are skipped (Warn); a global failure shows an error dialog instead of crashing Playnite.
        /// </summary>
        /// <param name="pluginName">The plugin name.</param>
        public static void CreateLogPackage(string pluginName)
        {
            MessageBoxResult response = API.Instance.Dialogs.ShowMessage(ResourceProvider.GetString("LOCCommonCreateLog"), pluginName, MessageBoxButton.YesNo);
            if (response != MessageBoxResult.Yes)
            {
                return;
            }

            string path = Path.Combine(PlaynitePaths.DataCachePath, pluginName + "_" + DateTime.Now.ToString("yyyy-MM-dd") + ".zip");

            try
            {
                int archivedCount = 0;
                FileSystem.DeleteFile(path);
                using (FileStream zipToOpen = new FileStream(path, FileMode.Create))
                {
                    using (ZipArchive archive = new ZipArchive(zipToOpen, ZipArchiveMode.Update))
                    {
                        foreach (string logFile in Directory.GetFiles(PlaynitePaths.ConfigRootPath, "*.log", SearchOption.TopDirectoryOnly))
                        {
                            string fileName = Path.GetFileName(logFile);
                            if (fileName == "cef.log" || fileName == "debug.log")
                            {
                                continue;
                            }

                            try
                            {
                                // FileShare.ReadWrite: Playnite may keep logs open (e.g. DesktopApp_d3d9.log under software rendering).
                                using (FileStream fileStream = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                                {
                                    ZipArchiveEntry entry = archive.CreateEntry(fileName);
                                    using (Stream entryStream = entry.Open())
                                    {
                                        fileStream.CopyTo(entryStream);
                                    }
                                }

                                archivedCount++;
                            }
                            catch (Exception ex)
                            {
                                Logger.Warn(ex, $"[CreateLogPackage] skipped inaccessible log file={fileName}");
                            }
                        }
                    }
                }

                Logger.Info($"[CreateLogPackage] archive created path={path} files={archivedCount}");
                _ = Process.Start(PlaynitePaths.DataCachePath);
            }
            catch (Exception ex)
            {
                // Do not use Common.LogError here: its notification action re-enters CreateLogPackage.
                Logger.Error(ex, $"[CreateLogPackage] failed plugin={pluginName} path={path}");
                try
                {
                    FileSystem.DeleteFile(path);
                }
                catch (Exception deleteEx)
                {
                    Logger.Warn(deleteEx, $"[CreateLogPackage] failed to delete incomplete archive path={path}");
                }

                API.Instance.Dialogs.ShowErrorMessage(
                    ResourceProvider.GetString("LOCCommonErrorCreateLogPackage"),
                    pluginName);
            }
        }


        /// <summary>
        /// Opens the settings view for a given external plugin, if available.
        /// </summary>
        /// <param name="externalPlugin">The ExternalPlugin enum value.</param>
        public static void ShowPluginSettings(ExternalPlugin externalPlugin)
        {
            try
            {
                Guid pluginId = GetPluginId(externalPlugin);
                Plugin plugin = API.Instance.Addons.Plugins.FirstOrDefault(x => x.Id == pluginId);
                if (plugin != null)
                {
                    _ = plugin.OpenSettingsView();
                }
            }
            catch (Exception ex)
            {
                Common.LogError(ex, false);
            }
        }


		public static string FormatTimeAgo(TimeSpan timeSpan)
		{
			if (timeSpan.TotalDays >= 365)
			{
				int years = (int)(timeSpan.TotalDays / 365);
				return string.Format(ResourceProvider.GetString(years == 1 ? "LOCCommonYearAgo" : "LOCCommonYearsAgo"), years);
			}
			if (timeSpan.TotalDays >= 30)
			{
				int months = (int)(timeSpan.TotalDays / 30);
				return string.Format(ResourceProvider.GetString(months == 1 ? "LOCCommonMonthAgo" : "LOCCommonMonthsAgo"), months);
			}
			if (timeSpan.TotalDays >= 1)
			{
				int days = (int)timeSpan.TotalDays;
				return string.Format(ResourceProvider.GetString(days == 1 ? "LOCCommonDayAgo" : "LOCCommonDaysAgo"), days);
			}
			if (timeSpan.TotalHours >= 1)
			{
				int hours = (int)timeSpan.TotalHours;
				return string.Format(ResourceProvider.GetString(hours == 1 ? "LOCCommonHourAgo" : "LOCCommonHoursAgo"), hours);
			}
			return ResourceProvider.GetString("LOCCommonToday");
		}
	}
}
