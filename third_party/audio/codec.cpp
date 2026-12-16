#include "binka_ue_encode.h"
#include "binka_ue_decode.h"
#include <cstdlib>
extern "C" __declspec(dllexport) int encode_pcm(void* pcm,uint32_t bytes,uint32_t rate,uint8_t channels,void** output,uint32_t* length) {
    return UECompressBinkAudio(pcm,bytes,rate,channels,3,1,65535,malloc,free,output,length);
}
extern "C" __declspec(dllexport) void free_encoded(void* data) { free(data); }
extern "C" __declspec(dllexport) UEBinkAudioDecodeInterface* decoder_api() { return UnrealBinkAudioDecodeInterface(); }
