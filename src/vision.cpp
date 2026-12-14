// HeadPilot 2.0. Separate x64 camera process. The parent owns the stdin pipe.
// Only sparse facial geometry is returned. No pixels leave this process.
#define NOMINMAX
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <wrl/client.h>
#include <cstdio>
#include <cmath>
#include <cstdint>
#include <cstdlib>
#include <vector>
#include <string>
#include <algorithm>
#include <thread>
#include <fstream>
#include <cstring>
using Microsoft::WRL::ComPtr;
using byte_t=unsigned char;
using u32=uint32_t;
using ptr=void*;
using Str=const char*;
struct Base{
    Str data; u32 size; Str path; int fd,delegate,env,system; Str version,cert,app,build,npu;
    int threads; bool xnn; Str cache,dir,token; int gpu; uintptr_t runtime,accel; ptr context;
};
struct Config{
    Base base;int mode,faces;float detect,presence,track;bool shapes,matrices;ptr callback,userdata;
};
struct Point3{float x,y,z;bool visible;float visibility;bool present;float presence;Str name;};
struct Category {int index;float score;Str name,display;};
template<class T> struct Group{ T* data;u32 n; };
struct Result{Group<Group<Point3>> faces;Group<Group<Category>> shapes;Group<ptr> matrices;};
static_assert(sizeof(Base)==144 && sizeof(Point3)==40 && sizeof(Result)==48);
static void check(HRESULT r){if(FAILED(r))throw r;}
static void error(const char* s){std::printf("E %s\n",s);std::fflush(stdout);}
struct Net {
    HMODULE h=LoadLibraryExW(L"libmediapipe.dll",nullptr,LOAD_LIBRARY_SEARCH_APPLICATION_DIR|LOAD_LIBRARY_SEARCH_SYSTEM32);
    template<class T>T sym(Str name){
        auto p=h?GetProcAddress(h,name):nullptr;if(!p)throw "engine";return reinterpret_cast<T>(p);
    }
    using Err=char**;
    int (*create)(Config*,ptr*,Err)=sym<decltype(create)>("MpFaceLandmarkerCreate");
    int (*detect)(ptr,ptr,ptr,int64_t,Result*,Err)=sym<decltype(detect)>("MpFaceLandmarkerDetectForVideo");
    void (*release)(Result*)=sym<decltype(release)>("MpFaceLandmarkerCloseResult");
    int (*close)(ptr,Err)=sym<decltype(close)>("MpFaceLandmarkerClose");
    int (*from)(int,int,int,byte_t*,int,ptr*,Err)=sym<decltype(from)>("MpImageCreateFromUint8Data");
    int (*file)(Str,ptr*,Err)=sym<decltype(file)>("MpImageCreateFromFile");
    void (*drop)(ptr)=sym<decltype(drop)>("MpImageFree");
    void (*freeMsg)(ptr)=sym<decltype(freeMsg)>("MpErrorFree");
    std::string model;
    ptr task=nullptr;
    char* msg=nullptr;
    int64_t last=0;
    Net(){
        std::ifstream f("face_landmarker.task",std::ios::binary);
        if(!f)throw "model";
        model.assign(std::istreambuf_iterator<char>(f),{});
        if(model.size()<3000000 || model.size()>12000000)throw "model";
        Config c{};c.base.data=model.data();c.base.size=(u32)model.size();c.base.fd=-1;c.base.delegate=1;
        c.base.system=3;c.base.threads=3;c.mode=2;c.faces=2;c.detect=.54f;c.presence=.55f;c.track=.5f;c.shapes=true;
        if(create(&c,&task,&msg)||!task)throw "init";
    }
    ~Net(){if(task)close(task,&msg);if(msg)freeMsg(msg);}
    int inspect(ptr img,int w,int hgt,int64_t at){
        Result r{};last=std::max(at,last+1);
        int status=detect(task,img,nullptr,last,&r,&msg);drop(img);
        if(status)throw "inference";
        int count=(int)r.faces.n;
        if(count==1 && r.faces.data[0].n<478){release(&r);throw "landmarks";}
        std::printf("F %lld %d %d %d",(long long)at,w,hgt,count);
        if(count==1){
            auto pts=r.faces.data[0].data;
            // Right eye (image left), left eye, nose, chin, forehead, outline.
            for(int i:{33,133,159,145,158,153,468,263,362,386,374,385,380,473,1,152,10,234,454,61,291,13,14})
                std::printf(" %.6f %.6f",pts[i].x,pts[i].y);
            float left=0,right=0;
            if(r.shapes.n){
                auto categories=r.shapes.data[0];
                for(u32 i=0;i<categories.n;i++){
                    auto& item=categories.data[i];if(!item.name)continue;
                    if(std::strcmp(item.name,"eyeBlinkLeft")==0)left=item.score;
                    if(std::strcmp(item.name,"eyeBlinkRight")==0)right=item.score;
                }
            }
            std::printf(" %.5f %.5f",left,right);
        }
        std::puts("");std::fflush(stdout);release(&r);return count;
    }
    int process(std::vector<byte_t>& rgb,int w,int height,int64_t at){
        ptr img=nullptr;
        if(from(1,w,height,rgb.data(),(int)rgb.size(),&img,&msg)!=0 || !img)throw "pixel";
        return inspect(img,w,height,at);
    }
};
// RGB32 from Media Foundation is BGRX. Lock2D returns the first logical
// line even when scanlines go backwards. Keep this path testable without a camera.
static void convert(const BYTE* pixels,LONG row,UINT32 w,UINT32 h,std::vector<byte_t>& rgb){
    for(UINT32 y=0;y<h;y++){
        auto in=pixels+ptrdiff_t(y)*row;auto out=rgb.data()+w*3*y;
        for(UINT32 x=0;x<w;x++,in+=4,out+=3){out[0]=in[2];out[1]=in[1];out[2]=in[0];}
    }
}
static int fixture(Net& net,Str path,int w,int h){
    ptr img=nullptr;
    if(net.file(path,&img,&net.msg)||!img)throw "fixture";
    auto width=net.sym<int(*)(ptr)>("MpImageGetWidth"),height=net.sym<int(*)(ptr)>("MpImageGetHeight");
    auto channels=net.sym<int(*)(ptr)>("MpImageGetChannels");
    auto data=net.sym<int(*)(ptr,byte_t**,char**)>("MpImageDataUint8");
    auto stride=net.sym<int(*)(ptr)>("MpImageGetWidthStep");
    byte_t* p=nullptr;
    if(w!=width(img)||h!=height(img)||w<1||h<1||w>4096||h>4096||channels(img)!=3||data(img,&p,&net.msg)||!p)throw "fixture";
    auto pitch=stride(img);if(pitch<3*w)throw "fixture";
    std::vector<byte_t> frame(size_t(w)*h*4),rgb(size_t(w)*h*3);
    int ok=0;
    for(int i=0;i<12;i++){
        LONG row=(i%2?-1:1)*(4*w);
        byte_t* first=frame.data()+(row<0?(h-1)*w*4:0);
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            const auto src=p+y*pitch+3*x;auto dst=first+y*row+4*x;
            dst[0]=src[2];dst[1]=src[1];dst[2]=src[0];
        }
        convert(first,row,w,h,rgb);
        ok+=net.process(rgb,w,h,1+i*33)==1;
    }
    net.drop(img);
    return ok==12?0:1;
}
struct Camera {
    ComPtr<IMFMediaSource> camera;
    ComPtr<IMFSourceReader> reader;
    UINT32 w=0,h=0;LONG pitch=0;
    ~Camera(){reader.Reset();if(camera)camera->Shutdown();}
    void open(int index){
        ComPtr<IMFAttributes> attrs;check(MFCreateAttributes(&attrs,2));
        check(attrs->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE,MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID));
        IMFActivate** list=nullptr;UINT32 count=0;check(MFEnumDeviceSources(attrs.Get(),&list,&count));
        ComPtr<IMFActivate> device;
        for(UINT32 i=0;i<count;i++){if((int)i==index)device=list[i];list[i]->Release();}
        CoTaskMemFree(list);
        if(!device)throw "camera";
        check(device->ActivateObject(IID_PPV_ARGS(camera.GetAddressOf())));
        ComPtr<IMFAttributes> flags;check(MFCreateAttributes(&flags,3));
        check(flags->SetUINT32(MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING,1));
        check(MFCreateSourceReaderFromMediaSource(camera.Get(),flags.Get(),&reader));
        const DWORD stream=MF_SOURCE_READER_FIRST_VIDEO_STREAM;
        ComPtr<IMFMediaType> preferred;double score=-1e9;
        for(DWORD i=0;i<200;i++){
            ComPtr<IMFMediaType> t;
            if(FAILED(reader->GetNativeMediaType(stream,i,&t)))break;
            UINT32 x=0,y=0,num=0,den=0;
            if(FAILED(MFGetAttributeSize(t.Get(),MF_MT_FRAME_SIZE,&x,&y))||!x||!y)continue;
            MFGetAttributeRatio(t.Get(),MF_MT_FRAME_RATE,&num,&den);
            double fps=den?double(num)/den:25;
            GUID sub{};t->GetGUID(MF_MT_SUBTYPE,&sub);
            if(sub!=MFVideoFormat_MJPG&&sub!=MFVideoFormat_YUY2&&sub!=MFVideoFormat_NV12&&sub!=MFVideoFormat_RGB32)continue;
            double q=-std::abs(double(x)-1280)-std::abs(double(y)-720)-(fps<20?1300:0)-std::abs(fps-30)*3+(sub==MFVideoFormat_NV12?15:0);
            if(q>score){score=q;preferred=t;}
        }
        if(preferred)reader->SetCurrentMediaType(stream,nullptr,preferred.Get());
        ComPtr<IMFMediaType> media;check(MFCreateMediaType(&media));
        check(media->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Video));
        check(media->SetGUID(MF_MT_SUBTYPE,MFVideoFormat_RGB32));
        check(reader->SetCurrentMediaType(stream,nullptr,media.Get()));
        updateFormat();
    }
    void updateFormat(){
        ComPtr<IMFMediaType> out;check(reader->GetCurrentMediaType(MF_SOURCE_READER_FIRST_VIDEO_STREAM,&out));
        GUID sub{};check(out->GetGUID(MF_MT_SUBTYPE,&sub));if(sub!=MFVideoFormat_RGB32)throw "format";
        check(MFGetAttributeSize(out.Get(),MF_MT_FRAME_SIZE,&w,&h));
        if(w<160||h<120||w>4096||h>4096)throw "format";
        pitch=(LONG)MFGetAttributeUINT32(out.Get(),MF_MT_DEFAULT_STRIDE,(UINT32)(-LONG(w*4)));
    }
    void run(Net& net){
        std::vector<byte_t> rgb((size_t)w*h*3);
        for(;;){
            DWORD flags=0;ComPtr<IMFSample> sample;
            check(reader->ReadSample(MF_SOURCE_READER_FIRST_VIDEO_STREAM,0,nullptr,&flags,nullptr,&sample));
            auto at=GetTickCount64();
            if(flags&(MF_SOURCE_READERF_ENDOFSTREAM|MF_SOURCE_READERF_ERROR))throw "stopped";
            if(flags&MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED){updateFormat();rgb.resize((size_t)w*h*3);}
            if(!sample)continue;
            ComPtr<IMFMediaBuffer> buf;check(sample->ConvertToContiguousBuffer(&buf));
            BYTE* pixels=nullptr;LONG row=pitch;
            ComPtr<IMF2DBuffer> lines;
            bool two=SUCCEEDED(buf.As(&lines))&&SUCCEEDED(lines->Lock2D(&pixels,&row));
            if(!two){
                DWORD size=0;check(buf->Lock(&pixels,nullptr,&size));
                if((uint64_t)std::abs(row)*h>size){buf->Unlock();throw "format";}
                if(row<0)pixels+=size_t(-row)*(h-1);
            }
            if(!pixels || std::abs(row)<LONG(4*w)){if(two)lines->Unlock2D();else buf->Unlock();throw "format";}
            convert(pixels,row,w,h,rgb);
            if(two)lines->Unlock2D();else buf->Unlock();
            net.process(rgb,w,h,(int64_t)at);
        }
    }
};
int main(int argc,char** argv){
    try{
        const std::string mode=argc>1?argv[1]:"";
        if(mode!="--camera" && mode!="--test" && mode!="--fixture")return 2;
        if(mode=="--camera"){
            if(argc!=3||GetFileType(GetStdHandle(STD_INPUT_HANDLE))!=FILE_TYPE_PIPE)return 2;
            std::thread([]{char c;DWORD n=0;ReadFile(GetStdHandle(STD_INPUT_HANDLE),&c,1,&n,nullptr);ExitProcess(0);}).detach();
        }
        Net net;
        if(mode=="--test"){std::vector<byte_t> blank(640*480*3,74);return net.process(blank,640,480,1)==0?0:1;}
        if(mode=="--fixture" && argc==5){
            return fixture(net,argv[2],atoi(argv[3]),atoi(argv[4]));
        }
        if(mode!="--camera")return 2;
        check(CoInitializeEx(nullptr,COINIT_MULTITHREADED));check(MFStartup(MF_VERSION));
        Camera cam;cam.open(atoi(argv[2]));cam.run(net);
    }catch(HRESULT r){std::printf("E %08lx\n",(unsigned long)r);return 3;}
    catch(Str e){error(e);return 4;}catch(...){error("internal");return 5;}
}
