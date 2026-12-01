# Build Tweaks

A client-side BepInEx mod for Valheim: ladders you walk up like a ramp, take ships apart with the hammer, see a piece's support colour before you build it, undo, area repair, fine placement; removing building pieces with the hammer costs no stamina, their materials go straight into your inventory, chests and furniture snap, and pieces turn to more angles.

Mod para Valheim (BepInEx, client-side): escadas que sobem como rampa, desmontar barcos com o martelo, veja a cor de sustentação antes de construir, desfazer, conserto em área, ajuste fino; remover peças com o martelo não gasta stamina, os materiais vão direto para o inventário, baús e móveis encaixam e as peças giram em mais ângulos.

For players, see [package/README.md](package/README.md). That file is also the Thunderstore page.
Para jogadores, veja [package/README.md](package/README.md).

Download: [Thunderstore](https://thunderstore.io/c/valheim/p/DJAventuras/BuildTweaks/) · [Nexus Mods](https://www.nexusmods.com/valheim/mods/4898) · [GitHub Releases](https://github.com/AbsollKeeper/BuildTweaks/releases)

Sister mods / mods irmãos: [Gather Tweaks](https://github.com/AbsollKeeper/GatherTweaks), [Build Tweaks](https://github.com/AbsollKeeper/BuildTweaks), [DigForHoe](https://github.com/AbsollKeeper/DigForHoe), [Resource Scanner](https://github.com/AbsollKeeper/ResourceScanner), [Ore Weak Spots](https://github.com/AbsollKeeper/OreWeakSpots), [Tree Weak Spots](https://github.com/AbsollKeeper/TreeWeakSpots).

## Building

`sh build.sh` compiles `src/*.cs` against the game's assemblies and installs the dll into `BepInEx/plugins/BuildTweaks/` (`sh build.sh nocopy` only compiles). Then `powershell -File pack.ps1` builds `dist/BuildTweaks-<version>.zip` from `package/`.

## License

MIT
