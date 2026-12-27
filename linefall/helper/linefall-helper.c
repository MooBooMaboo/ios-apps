/*
 * linefall-helper - resident payload for LINEFALL.
 * SPDX-License-Identifier: GPL-3.0-or-later
 *
 * An installed app may not look up functions in the PS VR2 system libraries it has loaded.
 * This payload can: it reads the loader's symbol tables with the payload SDK's kernel access
 * and tells the game where each function is. Names, not addresses, so any firmware the SDK
 * supports will do. It serves only the LINEFALL process, on 127.0.0.1:9097, and writes the
 * game's log to /data/linefall/log.txt. It changes nothing in the game or the system.
 *
 *   hello                      -> ok fw <version>
 *   sym <pid> <module> <name>  -> ok <address> | fail <why>
 *   log <text>                 -> ok
 */
#include <netinet/in.h>
#include <signal.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/socket.h>
#include <sys/stat.h>
#include <sys/sysctl.h>
#include <sys/syscall.h>
#include <unistd.h>

#include <ps5/kernel.h>
#include <ps5/klog.h>

#define NAME  "linefall-helper"
#define TITLE "PPSA97531"
#define PORT  9097

typedef struct { uint32_t app_id; uint64_t unknown1; char title_id[14]; char unknown2[0x3c]; } app_info_t;
int sceKernelGetAppInfo(pid_t pid, app_info_t *info);

static FILE *s_log;
static void say(const char *s)
{
    klog_printf("[linefall] %s\n", s);
    if (s_log) { fprintf(s_log, "%s\n", s); fflush(s_log); }
}

/* A second copy replaces the first. */
static void stop_older(void)
{
    int mib[4] = {CTL_KERN, KERN_PROC, 8 /* KERN_PROC_PROC */, 0};
    size_t size = 0;
    if (sysctl(mib, 4, NULL, &size, NULL, 0) != 0) return;
    uint8_t *buf = malloc(size);
    if (buf && sysctl(mib, 4, buf, &size, NULL, 0) == 0)
        for (uint8_t *p = buf; p < buf + size;) {
            int len = *(int *)p;
            if (len <= 0) break;
            pid_t pid = *(pid_t *)&p[72];
            if (pid != getpid() && strcmp((const char *)&p[447], NAME) == 0) kill(pid, SIGKILL);
            p += len;
        }
    free(buf);
}

static int is_game(pid_t pid)
{
    app_info_t ai;
    memset(&ai, 0, sizeof ai);
    return pid > 0 && sceKernelGetAppInfo(pid, &ai) == 0 && strncmp(ai.title_id, TITLE, 9) == 0;
}

static void answer(char *line, char *out, size_t cap)
{
    int pid;
    char mod[64], sym[96];
    if (strncmp(line, "log ", 4) == 0) {
        say(line + 4);
        snprintf(out, cap, "ok\n");
    } else if (strcmp(line, "hello") == 0) {
        snprintf(out, cap, "ok fw %08x\n", kernel_get_fw_version());
    } else if (sscanf(line, "sym %d %63s %95s", &pid, mod, sym) == 3) {
        uint32_t handle = 0;
        intptr_t at = 0;
        if (!is_game(pid)) snprintf(out, cap, "fail not LINEFALL\n");
        else if (kernel_dynlib_handle(pid, mod, &handle) != 0) snprintf(out, cap, "fail module not loaded\n");
        else if ((at = kernel_dynlib_dlsym(pid, handle, sym)) == 0) snprintf(out, cap, "fail no such symbol\n");
        else snprintf(out, cap, "ok %lx\n", (unsigned long)at);
    } else snprintf(out, cap, "fail bad request\n");
}

int main(void)
{
    signal(SIGPIPE, SIG_IGN);
    stop_older();
    syscall(SYS_thr_set_name, -1, NAME);
    mkdir("/data/linefall", 0777);
    s_log = fopen("/data/linefall/log.txt", "w");
    int srv = -1;
    for (int i = 0; srv < 0 && i < 20; i++) {
        struct sockaddr_in a;
        int one = 1;
        srv = socket(AF_INET, SOCK_STREAM, 0);
        setsockopt(srv, SOL_SOCKET, SO_REUSEADDR, &one, sizeof one);
        memset(&a, 0, sizeof a);
        a.sin_family = AF_INET;
        a.sin_port = htons(PORT);
        a.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
        if (bind(srv, (struct sockaddr *)&a, sizeof a) != 0 || listen(srv, 2) != 0) { close(srv); srv = -1; sleep(1); }
    }
    if (srv < 0) { say("helper: port 9097 is taken"); return 1; }
    say("helper: ready");
    for (;;) {
        int c = accept(srv, NULL, NULL);
        if (c < 0) continue;
        char line[512], out[128];
        size_t n = 0;
        char ch;
        while (recv(c, &ch, 1, 0) == 1) {
            if (ch != '\n') { if (n + 1 < sizeof line) line[n++] = ch; continue; }
            line[n] = 0; n = 0;
            answer(line, out, sizeof out);
            if (send(c, out, strlen(out), 0) < 0) break;
        }
        close(c);
    }
}
