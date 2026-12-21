// Bake the same bedrock for collision, rendering and height queries. Distances are
// in metres east and south. No generator, editor or route data in the player.
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <numeric>
#include <vector>

namespace {
constexpr int N = 2049, stride = 32;
constexpr double pitch = 1500.0 / (N-1);
using Grid = std::vector<float>;
uint16_t dem[513*513];
struct Segment { double x, z, u, v; };
struct Block { int x, z; };
std::vector<Segment> paths;
std::vector<Block> blocks;
Grid base(N*N), rock(N*N), weight(N*N), snow(N*N), cover(N*N), sky(N*N, 1);
std::vector<int> active;

double mix(double x, double y, double a) { return x+(y-x)*a; }
double clamp(double x) { return std::clamp(x,0.,1.); }
double ramp(double a, double b, double x) {
    double t=clamp((x-a)/(b-a));
    return t*t*(3-2*t);
}
uint32_t hash(int x,int z,int seed) {
    uint32_t h = uint32_t(x)*0x9e3779b1u ^ uint32_t(z)*0x6a5d39e9u ^ (1701u + seed*0x85ebca77u);
    h ^= h >> 16; h *= 0x7feb352du;
    h ^= h >> 15; h *= 0x846ca68bu;
    return h ^ (h>>16);
}
// Continuous gradient noise. Rotate successive frequencies independently.
double noise(double x,double z,int seed) {
    constexpr double d=.707106781;
    static constexpr double gx[]={1,d,0,-d,-1,-d,0,d}, gz[]={0,d,1,d,0,-d,-1,-d};
    int a=int(std::floor(x)), b=int(std::floor(z));
    x-=a; z-=b;
    auto dot=[&](int dx,int dz) {
        int g=hash(a+dx,b+dz,seed)&7;
        return gx[g]*(x-dx)+gz[g]*(z-dz);
    };
    auto fade=[](double f) {return f*f*f*(f*(f*6-15)+10);};
    return 1.85*mix(mix(dot(0,0),dot(1,0),fade(x)),mix(dot(0,1),dot(1,1),fade(x)),fade(z));
}
double height(int x,int z) {
    int col=std::min(x/4,511), row=std::min(z/4,511), k=row*513+col;
    double u=x*.25-col, v=z*.25-row;
    return ((u+v<=1 ? dem[k]*(1-u-v)+dem[k+1]*u+dem[k+513]*v :
       dem[k+514]*(u+v-1)+dem[k+1]*(1-v)+dem[k+513]*(1-u))-8192.)/256.;
}
// Warp the foot and crown of long straight scarps independently. A
// horizontal cut into a near-vertical wall exposes a much deeper face
// than an equal offset on the open summit.
double sample(double x, double z) {
    double u=x/pitch, v=z/pitch;
    int a=int(u), b=int(v), k=b*N+a;
    return mix(mix(base[k],base[k+1],u-a),mix(base[k+N],base[k+N+1],u-a),v-b);
}
double corridor(double x,double z) {
    double nearest=1e6;
    for(const auto &p:paths) {
        double dx=p.u-p.x, dz=p.v-p.z;
        double t=clamp(((x-p.x)*dx+(z-p.z)*dz)/std::max(.000001,dx*dx+dz*dz));
        double u=x-p.x-dx*t, v=z-p.z-dz*t;
        nearest=std::min(nearest,u*u+v*v);
    }
    return std::sqrt(nearest);
}
void prepare() {
    for (int z=0;z<64;z++) for (int x=0;x<64;x++) {
        int top=0;
        for(int j=0;j<=8;j++) for(int i=0;i<=8;i++)
            top=std::max(top,int(dem[(8*z+j)*513+8*x+i]));
        if(top >= (46+32)*256) blocks.push_back({x,z});
    }
    for (int z=0;z<N;z++) for(int x=0;x<N;x++) {
        int i=z*N+x;
        base[i]=rock[i]=float(height(x,z));
        if(base[i]>46) active.push_back(i);
    }
}
// Generate kilometre-scale continuity with narrower, oblique fracture sets.
// Use a gradient measured over 12 m so a single DEM triangle cannot form a band.
void uplift(int i) {
    double x=(i%N)*pitch, z=(i/N)*pitch, h=base[i];
    double dx=(base[i+8]-base[i-8])/(16*pitch), dz=(base[i+8*N]-base[i-8*N])/(16*pitch);
    double steep=ramp(.24,1.10,std::hypot(dx,dz));
    double path=corridor(x,z);
    double enabled=ramp(46,69,h)*ramp(4.5,16,path);
    weight[i]=enabled;
    if(enabled==0) return;
    double u=.83*x+.5578*z, v=.83*z-.5578*x;
    double a=u+9*noise(x/44,z/44,1)+1.8*noise(u/12,v/12,2);
    double b=v+8*noise(v/58,u/58,3)+1.7*noise(x/10,z/10,4);
    double fold=noise(a/87,b/67,5);
    double ribs=noise((a-.28*b)/28,(b+.23*a)/53,6);
    double spur=noise((b-.58*a)/17,(a+.58*b)/25,7);
    double ridge=1.-std::abs(ribs);
    double strength=.31+.46*steep+.28*ramp(74,134,h);
    double rockMass=14*fold+9*(ridge*ridge-.49)+3.8*(.27-std::abs(spur));
    double joint=noise((u-.38*v)/7.2,(v+.38*u)/16,8);
    double lip=noise((x+z)/8,(z-x)/13,9);
    double fractured=1.76*(.31-std::abs(joint)) + .85*lip
        + .72*(ramp(-.1,.10,lip+joint*.65)-.5);
    double detail=.31*noise(u/3.6,v/2.7,10)+.13*noise(x/1.7,z/2.3,11);
    // Intersect the ridge with inclined beds. Compress weathered benches
    // and concentrate displacement on short, irregular escarpments.
    double strata=(h+.31*u-.12*v+1.7*lip+1.4*joint+2*spur)*.14;
    double jointLine=std::floor(strata);
    double f=strata-jointLine;
    fractured+=(ramp(.34,.64,f)-f)*2.9;
    double ox=9*noise(x/26,z/26,15)+2.4*joint+.85*noise((x+.14*h)/4,(z-.27*h)/4,19);
    double oz=10*noise(u/24,v/26,16)+3*noise((x+.18*h)/8,(z-.07*h)/8,17)
        + .9*noise((u+.32*h)/4,(v-.09*h)/4,18);
    double recess=sample(x+ox,z+oz)-h;
    double cut=steep*(.7*noise((v+.2*h)/2.7,u/2.9,20)+1.35*lip);
    double delta=strength*rockMass+(.19+.85*steep+.16*ridge)*(fractured+detail)
        + cut + (.25+.37*steep)*recess;
    // Inclined planes of weakness cut notches from intact spurs. Their
    // widths vary along strike, avoiding a string of identical outcrops.
    double strike=x*.87+z*.493;
    double dip=z*.87-x*.493;
    double gully=noise((strike+.16*h+1.8*lip)/19,dip/37,22);
    double ravine=1.-ramp(.02,.32,std::abs(gully));
    double shelf=steep*(3.2*noise(strike/11,dip/24,23)-8.2*ravine);
    rock[i]+=float(enabled*std::clamp(delta+shelf,-29.,29.));
}
constexpr int dir[]={1,1+N,N,N-1,-1,-1-N,-N,1-N};
// Route runoff downhill, cutting valleys through the larger ribs. A short
// thermal erosion pass moves sharp loose tips into the adjacent scree.
void erode() {
    auto order=active;
    std::sort(order.begin(),order.end(),[](int i,int j){
        return rock[i]!=rock[j]?rock[i]>rock[j]:i<j;
    });
    Grid flow(N*N,1), bank(N*N);
    for(int i:order) {
        double sum=0;
        double falls[8];
        for(int k=0;k<8;k++) {
            double f=std::max(0.f,rock[i]-rock[i+dir[k]])*(k%2?.70710678:1.);
            falls[k]=f*f*f;
            sum+=falls[k];
        }
        if(sum>0) for(int k=0;k<8;k++)
            flow[i+dir[k]]+=float(flow[i]*falls[k]/sum);
    }
    for(int i:active) {
        double stream=0;
        for(int offset:dir) stream+=std::log(flow[i+offset]);
        rock[i]-=float(weight[i]*.30*std::min(8.,.32*std::log(flow[i])+.085*stream));
    }
    for(int pass=0;pass<3;pass++) {
        for(int i:active) {
            double excess=0;
            for(int k=0;k<8;k++) {
                double delta=rock[i+dir[k]]-rock[i];
                double threshold=(k%2?1.4142:1.)*pitch*1.28;
                excess+=std::copysign(std::max(0.,std::abs(delta)-threshold),delta);
            }
            bank[i]=float(.069*excess*weight[i]);
        }
        for(int i:active) rock[i]+=bank[i];
    }
}
// Shelter, sky visibility, wind and local slope control deposition. Smooth
// the *upper* surface of a drift so hollows fill and bare ribs remain sharp.
void deposit() {
    Grid fresh(N*N);
    for(int i:active) {
        double x=(i%N)*pitch, z=(i/N)*pitch;
        double gx=(rock[i+1]-rock[i-1])/(2*pitch), gz=(rock[i+N]-rock[i-N])/(2*pitch);
        double slope=std::hypot(gx,gz);
        double curve=0, occ=0;
        for(int k=0;k<8;k++) {
            double horizon=0;
            double length=(k%2?1.4142:1.)*pitch;
            for(int step:{1,2,5,11,24,46}) {
                double up=rock[i+dir[k]*step]-rock[i];
                horizon=std::max(horizon,up/(step*length));
                if(step==5) curve+=up/8;
            }
            occ+=horizon/std::sqrt(1+horizon*horizon);
        }
        double shade=clamp(occ/8-.21*slope/std::sqrt(1+slope*slope));
        sky[i]=float(1-ramp(46,57,base[i])*std::min(.64,shade*1.35));
        double sweep=noise((x+.48*z)/18,(z-.48*x)/9,12);
        double wear=noise(x/4.3,z/3.9,13);
        double level=rock[i]+6*noise(x/43,z/43,14)+4*sweep+1.9*wear;
        double catchment=clamp(.46+.3*curve+.42*shade-.18*gx+.32*sweep);
        double load=ramp(74,99,level+8*catchment)*(1-ramp(.48,1.08,slope-.42*catchment));
        double wind=std::abs(noise((x+.31*z)/8,(z-.31*x)/2.8,26));
        fresh[i]=float(load*(.33+1.14*catchment+.12*wear+.24*wind));
    }
    snow=fresh;
    Grid next(N*N);
    for(int pass=0;pass<5;pass++) {
        for(int i:active) {
            double mean=0;
            for(int offset:dir) mean+=rock[i+offset]+snow[i+offset];
            double bank=std::max(0.,mean/8-rock[i]);
            next[i]=float(std::min(1.90,mix(fresh[i], bank, .78)*ramp(.01,.28,fresh[i])));
        }
        snow.swap(next);
    }
    for(int i:active) {
        // Spread the thin fringe across multiple triangles. The surface shader
        // then resolves fine breaks in the edge without a triangular sawtooth.
        double bank=0;
        for(int k:dir) bank+=ramp(.025,.48,snow[i+k]);
        cover[i]=float(.58*ramp(.025,.48,snow[i])+.42*bank/8);
        rock[i]+=snow[i]*weight[i];
    }
}

void put16(int value) {
    std::putchar(value & 255);
    std::putchar((value>>8)&255);
}
int mainBake() {
    if(std::fread(dem,2,513*513,stdin)!=513*513) return 1;
    Segment p;
    while(std::scanf("%lf%lf%lf%lf",&p.x,&p.z,&p.u,&p.v)==4) paths.push_back(p);
    if(paths.empty()) return 2;
    prepare();
    // Restrict stencil reads to the inland region of this verified fixture.
    for(int i:active) if(std::min({i%N,i/N,N-1-i%N,N-1-i/N})<46) return 3;
    for(int i:active) uplift(i);
    // Widen the cuts around the toes of cliffs before the runoff pass.
    // Face width varies with the bedding instead of following the route.
    Grid toe(N*N);
    for(int i:active) {
        double w=0,mean=0;
        for(int k:dir){
            w+=std::abs(base[i+8*k]-base[i]);
            mean+=rock[i+7*k];
        }
        double amount=ramp(22,66,w)*weight[i];
        toe[i]=float(amount*.42*(mean/8-rock[i]));
    }
    for(int i:active) rock[i]+=toe[i];
    erode();
    for(int i:active) {
        double x=(i%N)*pitch, z=(i/N)*pitch, h=rock[i];
        double dx=(base[i+5]-base[i-5])/(10*pitch), dz=(base[i+5*N]-base[i-5*N])/(10*pitch);
        double steep=ramp(.6,1.85,std::hypot(dx,dz));
        double strike=x*.87+z*.493;
        double dip=z*.87-x*.493;
        double profile=noise((strike+.31*h)/4.8,(dip+.37*h)/8.3,24);
        double layer=noise((strike-.14*h)/17.,(h-.35*dip)/6.4,25);
        double scar=1.35*profile+1.05*layer+1.09*(ramp(-.09,.14,profile+layer)-.52);
        rock[i]+=float(steep*weight[i]*scar);
    }
    deposit();
    std::fwrite("ALP1",1,4,stdout);
    put16(int(blocks.size()));
    for(Block b:blocks) {
        std::putchar(b.x); std::putchar(b.z);
        for(int y=0;y<=stride;y++) for(int x=0;x<=stride;x++) {
            int i=(b.z*stride+y)*N+b.x*stride+x;
            long delta=std::lround((rock[i]-base[i])*1024);
            if(delta < -32768 || delta > 32767) return 4;
            put16(int(delta));
            std::putchar(int(std::lround(cover[i]*255)));
            std::putchar(int(std::lround(sky[i]*255)));
        }
    }
    return std::ferror(stdout)?5:0;
}
}
int main() { return mainBake(); }
