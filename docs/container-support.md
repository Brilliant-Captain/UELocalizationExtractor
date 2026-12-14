# Container formats / 容器格式

[中文目录](index.zh-CN.md) · [English index](index.en.md)

标准 PAK v1–v15 的读取入口覆盖旧索引、v8 两种标准布局、v9 冻结索引、v10 之后的编码与非编码记录、v12 UTF-8 路径、v13 扁平目录和 v14/v15 扩展包尾。压缩方式包括 Zlib、Gzip、Oodle、Zstd 和 LZ4。加密读取支持 AES-ECB 与带 IV 的 AES-CTR，需要提供正确密钥。

Standard PAK v1–v15 readers cover legacy indexes, both standard v8 layouts, frozen v9 indexes, encoded and nonencoded entries, UTF-8 paths, flat directories and extended trailers. Compression includes Zlib, Gzip, Oodle, Zstd and LZ4. AES-ECB and AES-CTR archives require the correct key.

IoStore 索引支持 v1–v12，包括新增加密字段和加密 TOC 分区。容器格式版本与资产的引擎版本分别处理；识别索引不表示任意资产结构都能转换。

IoStore indexes support v1–v12, including additional encryption metadata and encrypted TOC sections. Container versions and asset engine versions are separate; reading an index does not guarantee conversion of every asset layout.

以下情况需要额外输入或专用适配：厂商自定义魔数或包尾、缺失分卷、只有路径哈希而没有文件名目录、未知压缩或加密算法，以及包含删除标记且需要基容器合并的 IoStore 补丁。对应情况会报告原因。发布说明中的版本范围针对标准布局，不表示所有定制游戏格式均已适配。

Custom magic/trailers, missing partitions, hash-only filename indexes, unknown compression/encryption and IoStore deletion patches that require base-container merging need additional input or a dedicated adapter. These cases report a specific reason. Version ranges describe standard layouts, not every customized archive.
