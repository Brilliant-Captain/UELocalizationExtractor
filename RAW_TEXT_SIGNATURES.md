# Extended asset signatures

The regular extraction UI supports an extended scan for recognized FText and string-table layouts. CLI users can enable it for all asset files:

~~~powershell
.\UELocalizationExtractor.exe "D:\Exports" "D:\Tables\Game.locres" -raw-text-signatures=all -all-uexps
~~~

To limit this scan to assets containing particular byte strings, use a comma-separated signature list:

~~~powershell
.\UELocalizationExtractor.exe "D:\Exports" "D:\Tables\Game.locres" -raw-text-signatures=MyAssetType,AnotherType
~~~

Signatures select which assets receive extended identity-based parsing. They do not define translation text or invent namespace/key values. Broad signatures increase the scan scope; inspect the output report for sources and conflicts.

For unkeyed and ordinary FString candidates, use **Batch translation → Extract all text candidates** or the separate --all-strings CLI option. Review ordinary strings before translating them.
