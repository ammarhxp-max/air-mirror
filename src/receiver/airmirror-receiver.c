/*
 * Air Mirror receiver: the AirPlay receiving half of Air Mirror.
 *
 * It embeds UxPlay's protocol library (lib/, pinned commit in sidecars/uxplay/build-uxplay.ps1), advertises
 * the PC on the local network, requires an on-screen PIN for every new iPhone, and hands the iPhone's screen
 * video to the parent program. It does not decode or draw anything, and it never touches the audio.
 *
 * Talking to the parent (Air Mirror.exe):
 *   stdout  binary frames:  [type: 1 byte][length: 4 bytes, little endian][payload]
 *             type 1 = one H.264 access unit (Annex B)      type 2 = one event, a JSON object (UTF-8)
 *   stdin   when it closes, or "quit", the receiver stops (so a crashed parent never leaves it running)
 *   stderr  human-readable log lines. These never contain the PIN, device names or device identifiers.
 *
 * Nothing is written to disk and no keys are stored: every start is a fresh, random AirPlay identity.
 *
 * License: links UxPlay's lib/ (LGPL-2.1+ parts and the GPL-3.0 playfair part), so this binary is GPL-3.0.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <stdint.h>
#include <stdbool.h>
#include <stdarg.h>
#include <io.h>
#include <fcntl.h>
#include <windows.h>
#include <bcrypt.h>

#include "raop.h"
#include "dnssd.h"
#include "stream.h"
#include "logger.h"

#define RECEIVER_VERSION "0.1.0"

/* uxplay.cpp's default option values; features.inc refers to these names. */
static const bool hls_support = false;
static const bool h265_support = false;
/* UxPlay's name for "use PIN pairing": it becomes AirPlay feature bit 27, which makes the iPhone use the
   /pair-pin-start, /pair-setup-pin, /pair-verify handshake. With it false the iPhone uses /fp-setup, which has
   no PIN step at all (observed on a real iPhone). */
static const bool setup_legacy_pairing = true;

/* ---------- small helpers ---------- */
static double now_ms(void) {
    static LARGE_INTEGER freq;
    LARGE_INTEGER t;
    if (!freq.QuadPart) QueryPerformanceFrequency(&freq);
    QueryPerformanceCounter(&t);
    return (double)t.QuadPart * 1000.0 / (double)freq.QuadPart;
}
static double t0_ms;
static FILE *g_log = NULL;
static CRITICAL_SECTION g_log_lock, g_out_lock;

static volatile LONG g_stop = 0;
static volatile LONG g_reset_needed = 0;
static volatile LONG g_open_connections = 0;
static volatile LONG g_mirror_running = 0;
static volatile LONG64 g_video_calls = 0, g_video_bytes = 0, g_audio_calls = 0;
static volatile LONG64 g_last_feedback_ms = 0;
static volatile LONG64 g_last_pair_fail_ms = 0;

static void log_line(const char *fmt, ...) {
    char buf[1024];
    va_list ap;
    va_start(ap, fmt);
    vsnprintf(buf, sizeof buf, fmt, ap);
    va_end(ap);
    EnterCriticalSection(&g_log_lock);
    fprintf(stderr, "[%8.1f] %s\n", now_ms() - t0_ms, buf);
    fflush(stderr);
    if (g_log) { fprintf(g_log, "[%8.1f] %s\n", now_ms() - t0_ms, buf); fflush(g_log); }
    LeaveCriticalSection(&g_log_lock);
}
#define LOG(...) log_line(__VA_ARGS__)

/* ---------- output to the parent ---------- */
static void write_frame(unsigned char type, const void *data, size_t len) {
    unsigned char hdr[5];
    hdr[0] = type;
    hdr[1] = (unsigned char)(len & 0xff);
    hdr[2] = (unsigned char)((len >> 8) & 0xff);
    hdr[3] = (unsigned char)((len >> 16) & 0xff);
    hdr[4] = (unsigned char)((len >> 24) & 0xff);
    EnterCriticalSection(&g_out_lock);
    bool ok = fwrite(hdr, 1, 5, stdout) == 5 && (len == 0 || fwrite(data, 1, len, stdout) == len) && fflush(stdout) == 0;
    LeaveCriticalSection(&g_out_lock);
    if (!ok && !g_stop) {
        LOG("parent closed the pipe: stopping");
        InterlockedExchange(&g_stop, 1);
    }
}

/* body is the inside of a JSON object, already valid JSON, e.g.  "\"pin\":\"1234\"" */
static void emit(const char *name, const char *fmt, ...) {
    char body[256] = "";
    if (fmt && *fmt) {
        va_list ap;
        va_start(ap, fmt);
        vsnprintf(body, sizeof body, fmt, ap);
        va_end(ap);
    }
    char json[400];
    int n = snprintf(json, sizeof json, "{\"e\":\"%s\"%s%s}", name, *body ? "," : "", body);
    if (n > 0 && n < (int)sizeof json) write_frame(2, json, (size_t)n);
}

/* Keep only characters that are safe inside a JSON string and carry no meaning. */
static void sanitize(const char *in, char *out, size_t cap) {
    size_t j = 0;
    for (size_t i = 0; in && in[i] && j + 1 < cap; i++) {
        char c = in[i];
        if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == ',' || c == '.' || c == '-' || c == '_') out[j++] = c;
    }
    out[j] = 0;
}

/* ---------- raop callbacks ---------- */
static int g_lib_log_level = LOGGER_WARNING;
static void cb_log(void *cls, int level, const char *msg) {
    (void)cls;
    /* The library prints the PIN and device identifiers at INFO level. Never pass those on. */
    if (strstr(msg, "PIN") || strstr(msg, "device_id") || strstr(msg, "deviceID") || strstr(msg, "deviceid")) return;
    if (level <= LOGGER_ERR && (strstr(msg, "Authentication Failure") || strstr(msg, "authentication failed") || strstr(msg, "authentication_failed"))) {
        LONG64 t = (LONG64)now_ms();
        if (t - g_last_pair_fail_ms > 1000) { g_last_pair_fail_ms = t; emit("pair-failed", NULL); }
    }
    if (level <= g_lib_log_level) LOG("lib[%d] %s", level, msg);
}
static void cb_conn_init(void *cls) { (void)cls; LONG n = InterlockedIncrement(&g_open_connections); g_last_feedback_ms = (LONG64)now_ms(); LOG("conn_init (open=%ld)", n); }
static void cb_conn_destroy(void *cls) { (void)cls; LONG n = InterlockedDecrement(&g_open_connections); LOG("conn_destroy (open=%ld)", n); }
static void cb_conn_feedback(void *cls) { (void)cls; g_last_feedback_ms = (LONG64)now_ms(); }
static void cb_conn_reset(void *cls, int reason) {
    (void)cls;
    LOG("conn_reset reason=%d", reason);
    emit("lost", "\"reason\":%d", reason);
    InterlockedExchange(&g_reset_needed, 1);
}
static void cb_video_reset(void *cls, reset_type_t t) { (void)cls; LOG("video_reset type=%d", (int)t); }
static void cb_video_pause(void *cls) { (void)cls; LOG("video_pause"); }
static void cb_video_resume(void *cls) { (void)cls; LOG("video_resume"); }
static void cb_video_flush(void *cls) { (void)cls; }
static void cb_audio_flush(void *cls) { (void)cls; }
static int cb_video_set_codec_and_size(void *cls, video_codec_t codec, unsigned short ws, unsigned short hs,
                                       unsigned short xo, unsigned short yo, unsigned short w, unsigned short h) {
    (void)cls; (void)xo; (void)yo; (void)ws; (void)hs;
    LOG("video codec=%s size=%ux%u", codec == VIDEO_CODEC_H265 ? "H.265" : codec == VIDEO_CODEC_H264 ? "H.264" : "unknown", w, h);
    emit("video", "\"codec\":\"%s\",\"w\":%u,\"h\":%u", codec == VIDEO_CODEC_H265 ? "h265" : codec == VIDEO_CODEC_H264 ? "h264" : "unknown", w, h);
    return 0;
}
static void cb_video_process(void *cls, raop_ntp_t *ntp, video_decode_struct *d) {
    (void)cls; (void)ntp;
    InterlockedIncrement64(&g_video_calls);
    InterlockedExchangeAdd64(&g_video_bytes, d->data_len);
    if (d->is_h265) return;                       /* not advertised, so not expected */
    write_frame(1, d->data, (size_t)d->data_len);
}
static void cb_audio_process(void *cls, raop_ntp_t *ntp, audio_decode_struct *d) {
    (void)cls; (void)ntp; (void)d;                /* audio is not played in this version */
    InterlockedIncrement64(&g_audio_calls);
}
static void cb_audio_get_format(void *cls, unsigned char *ct, unsigned short *spf, bool *usingScreen, bool *isMedia, uint64_t *fmt) {
    (void)cls; (void)ct; (void)spf; (void)usingScreen; (void)isMedia; (void)fmt;
}
static double cb_audio_set_client_volume(void *cls) { (void)cls; return 0.0; }
static void cb_audio_set_volume(void *cls, float v) { (void)cls; (void)v; }
static void cb_audio_set_metadata(void *cls, const void *b, int n) { (void)cls; (void)b; (void)n; }
static void cb_audio_set_coverart(void *cls, const void *b, int n) { (void)cls; (void)b; (void)n; }
static void cb_audio_stop_coverart(void *cls) { (void)cls; }
static void cb_audio_remote_control_id(void *cls, const char *a, const char *b) { (void)cls; (void)a; (void)b; }
static void cb_audio_set_progress(void *cls, uint32_t *a, uint32_t *b, uint32_t *c) { (void)cls; (void)a; (void)b; (void)c; }
static void cb_mirror_video_running(void *cls, bool running) {
    (void)cls;
    InterlockedExchange(&g_mirror_running, running ? 1 : 0);
    LOG("mirror_video_running=%d", running);
    emit(running ? "mirror-start" : "mirror-stop", NULL);
}
static void cb_report_client_request(void *cls, char *deviceid, char *model, char *name, bool *admit) {
    (void)cls; (void)deviceid; (void)name;        /* never logged, never forwarded */
    char m[48];
    sanitize(model, m, sizeof m);
    LOG("connection request");
    emit("client", "\"model\":\"%s\"", m);
    *admit = true;                                /* admission is decided by the PIN, not here */
}
static void cb_display_pin(void *cls, char *pin) {
    (void)cls;
    char p[16];
    size_t j = 0;
    for (size_t i = 0; pin && pin[i] && j + 1 < sizeof p; i++) if (pin[i] >= '0' && pin[i] <= '9') p[j++] = pin[i];
    p[j] = 0;
    LOG("PIN requested");
    emit("pin", "\"pin\":\"%s\"", p);
}
static void cb_register_client(void *cls, const char *id, const char *pk, const char *name) {
    (void)cls; (void)id; (void)pk; (void)name;
    LOG("iPhone paired by PIN (not remembered)");
    emit("paired", NULL);
}
static bool cb_check_register(void *cls, const char *pk) { (void)cls; (void)pk; return false; /* always ask for the PIN */ }
/* Same value uxplay.cpp returns in on-screen-PIN mode: "no password, the PIN is used instead". */
static const char *cb_passwd(void *cls, int *len) { (void)cls; *len = -2; return NULL; }
static void cb_export_dacp(void *cls, const char *a, const char *b) { (void)cls; (void)a; (void)b; }
static void cb_on_video_play(void *cls, const char *l, const float s) { (void)cls; (void)l; (void)s; }
static void cb_on_video_scrub(void *cls, const float p) { (void)cls; (void)p; }
static void cb_on_video_rate(void *cls, const float r) { (void)cls; (void)r; }
static void cb_on_video_stop(void *cls) { (void)cls; }
static void cb_on_video_acquire_playback_info(void *cls, playback_info_t *p) { (void)cls; (void)p; }
static float cb_on_video_playlist_remove(void *cls) { (void)cls; return 0.0f; }
static void cb_get_custom_profile(void *cls, const char **p) { (void)cls; *p = NULL; }

static BOOL WINAPI ctrl_handler(DWORD t) { (void)t; InterlockedExchange(&g_stop, 1); return TRUE; }

/* The parent closing our stdin (or sending "quit") is the normal way to stop. */
static DWORD WINAPI stdin_watcher(LPVOID p) {
    (void)p;
    HANDLE in = GetStdHandle(STD_INPUT_HANDLE);
    char buf[64];
    DWORD n;
    while (ReadFile(in, buf, sizeof buf, &n, NULL) && n > 0) {
        if (memchr(buf, 'q', n)) break;
    }
    if (!g_stop) LOG("stdin closed or quit: stopping");
    InterlockedExchange(&g_stop, 1);
    return 0;
}

static int start_receiver(raop_t **out_raop, dnssd_t **out_dnssd, const char *name, unsigned short *out_port) {
    unsigned char hw[6];
    char mac[18];
    if (BCryptGenRandom(NULL, hw, sizeof hw, BCRYPT_USE_SYSTEM_PREFERRED_RNG) != 0) { LOG("random failed"); return -1; }
    hw[0] = (unsigned char)((hw[0] & ~0x01) | 0x02);  /* locally administered, unicast: a random identity, not the PC's real MAC */
    snprintf(mac, sizeof mac, "%02x:%02x:%02x:%02x:%02x:%02x", hw[0], hw[1], hw[2], hw[3], hw[4], hw[5]);

    int derr = 0;
    dnssd_t *dnssd = dnssd_init(name, (int)strlen(name), (const char *)hw, 6, /*pin_pw: onscreen pin*/ 1, &derr);
    if (derr || !dnssd) { LOG("dnssd_init failed: %d", derr); return -2; }
#include "features.inc"

    raop_callbacks_t cbs;
    memset(&cbs, 0, sizeof cbs);
    cbs.conn_init = cb_conn_init;                 cbs.conn_destroy = cb_conn_destroy;
    cbs.conn_reset = cb_conn_reset;               cbs.conn_feedback = cb_conn_feedback;
    cbs.audio_process = cb_audio_process;         cbs.video_process = cb_video_process;
    cbs.audio_flush = cb_audio_flush;             cbs.video_flush = cb_video_flush;
    cbs.video_pause = cb_video_pause;             cbs.video_resume = cb_video_resume;
    cbs.video_reset = cb_video_reset;
    cbs.video_set_codec_and_size = cb_video_set_codec_and_size;
    cbs.audio_set_client_volume = cb_audio_set_client_volume;
    cbs.audio_set_volume = cb_audio_set_volume;   cbs.audio_get_format = cb_audio_get_format;
    cbs.audio_set_metadata = cb_audio_set_metadata;
    cbs.audio_set_coverart = cb_audio_set_coverart;
    cbs.audio_stop_coverart_rendering = cb_audio_stop_coverart;
    cbs.audio_remote_control_id = cb_audio_remote_control_id;
    cbs.audio_set_progress = cb_audio_set_progress;
    cbs.mirror_video_running = cb_mirror_video_running;
    cbs.report_client_request = cb_report_client_request;
    cbs.display_pin = cb_display_pin;             cbs.register_client = cb_register_client;
    cbs.check_register = cb_check_register;       cbs.passwd = cb_passwd;
    cbs.export_dacp = cb_export_dacp;
    cbs.on_video_play = cb_on_video_play;         cbs.on_video_scrub = cb_on_video_scrub;
    cbs.on_video_rate = cb_on_video_rate;         cbs.on_video_stop = cb_on_video_stop;
    cbs.on_video_acquire_playback_info = cb_on_video_acquire_playback_info;
    cbs.on_video_playlist_remove = cb_on_video_playlist_remove;
    cbs.get_custom_profile = cb_get_custom_profile;

    raop_t *raop = raop_init(&cbs);
    if (!raop) { LOG("raop_init failed"); return -3; }
    raop_set_log_callback(raop, cb_log, NULL);
    raop_set_log_level(raop, g_lib_log_level);
    if (raop_init2(raop, /*nohold*/ 0, mac, "")) { LOG("raop_init2 failed"); return -4; }   /* "" = no key file: nothing is persisted */

    raop_set_plist(raop, "width", 1920);
    raop_set_plist(raop, "height", 1080);
    raop_set_plist(raop, "refreshRate", 60);
    raop_set_plist(raop, "maxFPS", 60);
    /* Turns the PIN requirement ON. Without this call the library treats every client as already verified. */
    raop_set_plist(raop, "pin", 0);               /* 0 = a random 4-digit PIN each time */

    unsigned short tcp[3] = {7100, 7000, 7001};   /* same fixed ports as uxplay -p */
    unsigned short udp[3] = {7011, 6001, 6000};
    raop_set_tcp_ports(raop, tcp);
    raop_set_udp_ports(raop, udp);
    unsigned short port = raop_get_port(raop);
    int hrc = raop_start_httpd(raop, &port);
    if (hrc < 0) { LOG("could not listen on the receiver port (httpd %d)", hrc); return -7; }
    raop_set_port(raop, port);
    raop_set_dnssd(raop, dnssd);

    if (dnssd_register_raop(dnssd, port))    { LOG("dnssd_register_raop failed"); return -5; }
    if (dnssd_register_airplay(dnssd, port)) { LOG("dnssd_register_airplay failed"); return -6; }
    LOG("announcing on TCP port %u", port);
    *out_raop = raop; *out_dnssd = dnssd; *out_port = port;
    return 0;
}

int main(int argc, char **argv) {
    const char *name = "Air Mirror";
    const char *logpath = NULL;
    for (int i = 1; i < argc; i++) {
        if (!strcmp(argv[i], "--name") && i + 1 < argc) name = argv[++i];
        else if (!strcmp(argv[i], "--log") && i + 1 < argc) logpath = argv[++i];
        else if (!strcmp(argv[i], "--lib-log") && i + 1 < argc) g_lib_log_level = atoi(argv[++i]);
        else if (!strcmp(argv[i], "--version")) { fprintf(stderr, "airmirror-receiver %s\n", RECEIVER_VERSION); return 0; }
        else { fprintf(stderr, "usage: airmirror-receiver [--name NAME] [--log FILE] [--lib-log 0-8] [--version]\n"); return 2; }
    }
    InitializeCriticalSection(&g_log_lock);
    InitializeCriticalSection(&g_out_lock);
    t0_ms = now_ms();
    _setmode(_fileno(stdout), _O_BINARY);
    if (logpath) { g_log = fopen(logpath, "w"); if (!g_log) { fprintf(stderr, "cannot open log file\n"); return 3; } }
    ntp_global_init();                                   /* Windows: timestamp frequency + Winsock */
    SetConsoleCtrlHandler(ctrl_handler, TRUE);
    CreateThread(NULL, 0, stdin_watcher, NULL, 0, NULL);

    raop_t *raop = NULL; dnssd_t *dnssd = NULL; unsigned short port = 0;
    int rc = start_receiver(&raop, &dnssd, name, &port);
    if (rc) { emit("error", "\"code\":%d", rc); LOG("start failed: %d", rc); return 10; }
    emit("started", "\"port\":%u,\"version\":\"%s\"", port, RECEIVER_VERSION);
    emit("announced", NULL);

    double next_stat = now_ms() + 2000;
    LONG64 pv = 0;
    while (!g_stop) {
        Sleep(200);
        if (g_open_connections > 0 && now_ms() - (double)g_last_feedback_ms > 15000.0 && !g_reset_needed) {
            LOG("no client heartbeat for 15 s: treating the connection as lost");
            emit("lost", "\"reason\":-1");
            InterlockedExchange(&g_reset_needed, 1);
        }
        if (g_reset_needed) {                              /* same recovery sequence as uxplay.cpp */
            InterlockedExchange(&g_reset_needed, 0);
            LOG("recovering: stop httpd, drop connections, restart httpd");
            raop_stop_httpd(raop);
            raop_remove_known_connections(raop);
            unsigned short p2 = raop_get_port(raop);
            int hrc = raop_start_httpd(raop, &p2);
            if (hrc < 0) { emit("error", "\"code\":-8"); LOG("could not restart after a lost connection"); break; }
            raop_set_port(raop, p2);
            emit("recovered", NULL);
        }
        if (now_ms() >= next_stat) {
            next_stat += 2000;
            if (g_mirror_running) { LONG64 v = g_video_calls; emit("stats", "\"fps\":%.0f", (v - pv) / 2.0); pv = v; }
            else pv = g_video_calls;
        }
    }

    LOG("stopping");
    emit("stopping", NULL);
    raop_destroy(raop);
    dnssd_unregister_raop(dnssd);
    dnssd_unregister_airplay(dnssd);
    dnssd_destroy(dnssd);
    LOG("clean exit");
    if (g_log) fclose(g_log);
    return 0;
}
