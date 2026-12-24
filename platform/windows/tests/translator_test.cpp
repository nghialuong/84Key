//
//  translator_test.cpp
//  84Key — Windows host: fixture corpus against the output translator.
//
//  core/tests/typing_sim_test.cpp checks the engine against a model of the
//  macOS host. This runs the same fixture files through the code the Windows
//  host actually ships (key84::Translator), with a sink that applies the edits
//  to a text buffer the way an edit control would.
//
//  Every case is typed five times: default batch sending, step-by-step sending,
//  the paced browser path, the autocomplete workaround, and select-and-overwrite.
//  The text on screen must be identical in all five, so a sending strategy can never change what
//  is typed, only how it is delivered.
//
//  The translator has no Windows dependency, so this builds and runs on every
//  platform the engine does.
//
//  Usage: translator_test <core/tests/cases> <core/data>
//

#include <cstdio>
#include <cstring>
#include <map>
#include <string>
#include <vector>

#include "Translator.h"
#include "fixtures.h"

using namespace std;

extern int vLanguage, vInputType, vCodeTable, vCheckSpelling, vUseModernOrthography;
extern int vAutoDetectEnglish, vFixRecommendBrowser, vSendKeyStepByStep, vFixWebContentEditor;

namespace {

// Applies edits the way a plain edit control does: one Backspace removes one
// UTF-16 code unit, text is inserted at the end.
class BufferSink : public key84::KeySink {
public:
    u16string buffer;
    int flushes = 0;

    void backspace() override { if (!buffer.empty()) buffer.pop_back(); }
    void text(const Uint16* units, int count) override {
        for (int i = 0; i < count; i++) buffer.push_back((char16_t)units[i]);
    }
    void key(Uint16 vk, bool) override {
        if (vk == KEY_DELETE) backspace();
    }
    // Text typed next replaces the selection: same effect as deleting it.
    void selectLeft(int count, bool) override { for (int i = 0; i < count; i++) backspace(); }
    void pause(int) override {}
    void flush() override { flushes++; }
};

struct Stroke { Uint16 vk; bool shift; };

// ASCII character -> the key that types it, derived from the engine's own
// key-code table so this file cannot disagree with it.
const map<char, Stroke>& strokeMap() {
    static map<char, Stroke> m;
    if (!m.empty()) return m;
    for (int caps = 1; caps >= 0; caps--) {
        for (Uint32 vk = 0; vk < 256; vk++) {
            Uint16 ch = keyCodeToCharacter(vk | (caps ? CAPS_MASK : 0));
            if (ch > 0 && ch < 128)
                m[(char)ch] = Stroke{(Uint16)vk, caps != 0};
        }
    }
    m[' '] = Stroke{(Uint16)KEY_SPACE, false};
    return m;
}

string toUtf8(const u16string& s) {
    string o;
    for (char16_t c : s) {
        if (c < 0x80) o.push_back((char)c);
        else if (c < 0x800) { o.push_back((char)(0xC0 | (c >> 6))); o.push_back((char)(0x80 | (c & 0x3F))); }
        else { o.push_back((char)(0xE0 | (c >> 12))); o.push_back((char)(0x80 | ((c >> 6) & 0x3F))); o.push_back((char)(0x80 | (c & 0x3F))); }
    }
    return o;
}

using fixtures::rstrip;
using fixtures::readFile;

// Type `keys` from a clean engine state and return what is on screen.
// "{BS}" presses Backspace; uppercase and shifted punctuation hold Shift.
string typeKeys(const string& keys, const key84::TargetApp& app) {
    BufferSink sink;
    key84::Translator translator(sink);
    translator.init();
    const map<char, Stroke>& strokes = strokeMap();

    for (size_t i = 0; i < keys.size(); i++) {
        key84::KeyPress press;
        bool isBackspace = keys.compare(i, 4, "{BS}") == 0;
        char literal = keys[i];
        if (isBackspace) {
            press.vk = KEY_DELETE;
            i += 3;
        } else {
            map<char, Stroke>::const_iterator it = strokes.find(literal);
            if (it == strokes.end()) continue; // not typeable on a US layout
            press.vk = it->second.vk;
            press.shift = it->second.shift;
        }
        if (!translator.keyDown(press, app)) {
            // Not consumed: the application handles the key itself.
            if (isBackspace) sink.backspace();
            else sink.buffer.push_back((char16_t)(unsigned char)literal);
        }
    }
    return toUtf8(sink.buffer);
}

struct Mode {
    const char* name;
    int stepByStep, webEditor, fixRecommend;
    bool browser;
    bool selectOverwrite;
};

const Mode kModes[] = {
    {"batch",            0, 0, 0, false, false},
    {"step-by-step",     1, 0, 0, false, false},
    {"paced-browser",    0, 1, 0, true,  false},
    {"autocomplete",     0, 0, 1, false, false},
    {"select-overwrite", 0, 0, 0, false, true},
};

int g_pass = 0, g_fail = 0, g_skipped = 0;

void expectTyped(const string& where, const string& keys, const string& expected) {
    for (const Mode& mode : kModes) {
        vSendKeyStepByStep = mode.stepByStep;
        vFixWebContentEditor = mode.webEditor;
        vFixRecommendBrowser = mode.fixRecommend;
        key84::TargetApp app;
        app.browser = mode.browser;
        app.replaceBySelection = mode.selectOverwrite;
        string got = rstrip(typeKeys(keys, app));
        if (got == expected) {
            g_pass++;
        } else {
            g_fail++;
            printf("  [FAIL] %s [%s]  \"%s\" -> \"%s\"  (expect \"%s\")\n",
                   where.c_str(), mode.name, keys.c_str(), got.c_str(), expected.c_str());
        }
    }
    vSendKeyStepByStep = 0; vFixWebContentEditor = 0; vFixRecommendBrowser = 0;
}

void resetFixtureOptions() {
    vLanguage = 1; vCodeTable = 0;
    vInputType = 0; vAutoDetectEnglish = 0; vUseModernOrthography = 1; vCheckSpelling = 1;
}

void check(bool ok, const char* what) {
    printf("  [%s] %s\n", ok ? "PASS" : "FAIL", what);
    ok ? g_pass++ : g_fail++;
}

// Behaviour the fixture files cannot express.
void runHostChecks() {
    printf("\n== Host behaviour ==\n");
    key84::TargetApp app;

    resetFixtureOptions();
    vLanguage = 0;
    check(typeKeys("tieengs vieejt", app) == "tieengs vieejt",
          "English mode leaves every key to the application");

    // Unicode Compound stores a marked vowel as base letter + combining mark.
    // Deleting it must remove both code units, or the mark is left behind on
    // whatever comes before the caret.
    resetFixtureOptions();
    vCodeTable = 3;
    {
        string typed = typeKeys("as", app);
        check(typed == "a\xCC\x81", "Unicode Compound types the mark as a combining character");
        check(typeKeys("as{BS}", app).empty(), "Backspace removes a compound character whole");
        check(typeKeys("bas{BS}", app) == "b", "Backspace on a compound character keeps the letter before it");
    }

    // One key press is delivered to the application in one piece.
    resetFixtureOptions();
    {
        BufferSink sink;
        key84::Translator translator(sink);
        translator.init();
        const map<char, Stroke>& strokes = strokeMap();
        key84::KeyPress a; a.vk = strokes.at('a').vk;
        key84::KeyPress s; s.vk = strokes.at('s').vk;
        bool first = translator.keyDown(a, app);
        bool second = translator.keyDown(s, app);
        check(!first && second && sink.flushes == 1 && toUtf8(sink.buffer) == "\xC3\xA1",
              "a transform is consumed and flushed exactly once");
    }
    resetFixtureOptions();
}

} // namespace

int main(int argc, char** argv) {
    if (argc < 3) {
        fprintf(stderr, "usage: translator_test <cases dir> <data dir>\n");
        return 2;
    }
    string casesDir = argv[1], dataDir = argv[2];

    // Without the dictionaries English detection silently switches itself off,
    // and the detection fixtures would fail for a reason that has nothing to do
    // with the code under test.
    string english, viet;
    if (!readFile(dataDir + "/english_words.dat", english) || !readFile(dataDir + "/viet_telex.dat", viet)) {
        fprintf(stderr, "cannot read the dictionaries in %s\n", dataDir.c_str());
        return 2;
    }
    initEnglishDict((const Byte*)english.data(), (int)english.size());
    initVietByTelexDict((const Byte*)viet.data(), (int)viet.size());
    if (!isEnglishDictReady()) {
        fprintf(stderr, "the English dictionary did not load\n");
        return 2;
    }

    vector<fixtures::Case> cases = fixtures::load(casesDir, g_skipped);
    printf("== %d fixtures through the Windows output translator ==\n", (int)cases.size());
    for (const fixtures::Case& c : cases) {
        resetFixtureOptions();
        vInputType = c.inputType;
        vAutoDetectEnglish = c.detectEnglish;
        vUseModernOrthography = c.modernOrthography;
        vCheckSpelling = c.checkSpelling;
        expectTyped(c.where, c.keys, c.expected);
    }

    int fixtureChecks = g_pass + g_fail;
    runHostChecks();

    printf("\n%d passed, %d failed (%d engine-only fixture lines skipped)\n", g_pass, g_fail, g_skipped);
    // A wrong directory or an emptied corpus must not read as success.
    if (fixtureChecks < 200) {
        printf("only %d fixture checks ran; expected the full corpus\n", fixtureChecks);
        return 1;
    }
    return g_fail == 0 ? 0 : 1;
}
