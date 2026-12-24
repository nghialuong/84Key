//
//  fixtures.h
//  84Key — Windows host tests: reads the typing fixtures in core/tests/cases.
//
//  Shared by the translator test (portable) and the hook test (Windows only) so
//  both type exactly the same cases.
//

#ifndef KEY84_TEST_FIXTURES_H
#define KEY84_TEST_FIXTURES_H

#include <cstdio>
#include <algorithm>
#include <filesystem>
#include <string>
#include <system_error>
#include <vector>

namespace fixtures {

struct Case {
    std::string where;      // "file.txt:line"
    std::string keys;       // "{BS}" presses Backspace; uppercase holds Shift
    std::string expected;   // UTF-8, trailing whitespace removed
    // Options in force for this case (see core/tests/cases/sample.txt).
    int inputType = 0;
    int detectEnglish = 0;
    int modernOrthography = 1;
    int checkSpelling = 1;
};

inline std::string rstrip(const std::string& s) {
    size_t b = s.find_last_not_of(" \t\r\n");
    return b == std::string::npos ? std::string() : s.substr(0, b + 1);
}

inline std::string lstrip(const std::string& s) {
    size_t a = s.find_first_not_of(" \t");
    return a == std::string::npos ? std::string() : s.substr(a);
}

inline bool readFile(const std::string& path, std::string& out) {
    FILE* f = fopen(path.c_str(), "rb");
    if (!f) return false;
    char chunk[65536]; size_t n;
    while ((n = fread(chunk, 1, sizeof chunk, f)) > 0) out.append(chunk, n);
    fclose(f);
    return true;
}

// Loads every "<keys> => <expected>" (or TAB-separated) line of every *.txt in
// `dir`, in file-name order. Lines that hold only the expected Vietnamese text
// have their keystrokes derived by the harness in core/tests; they exercise the
// engine rather than the host and are counted in `skipped` instead.
inline std::vector<Case> load(const std::string& dir, int& skipped) {
    std::vector<Case> cases;
    std::vector<std::string> files;
    {
        std::error_code ec;
        for (std::filesystem::directory_iterator it(dir, ec), end; !ec && it != end; it.increment(ec)) {
            std::string n = it->path().filename().string();
            if (n.size() > 4 && n.compare(n.size() - 4, 4, ".txt") == 0) files.push_back(n);
        }
    }
    std::sort(files.begin(), files.end());

    for (const std::string& name : files) {
        std::string data;
        if (!readFile(dir + "/" + name, data)) continue;

        Case mode; // the options part is carried from line to line
        bool roundtrip = false;
        int lineNo = 0;
        size_t pos = 0;
        while (pos <= data.size()) {
            size_t nl = data.find('\n', pos);
            std::string line = data.substr(pos, nl == std::string::npos ? std::string::npos : nl - pos);
            pos = (nl == std::string::npos) ? data.size() + 1 : nl + 1;
            lineNo++;

            size_t a = line.find_first_not_of(" \t\r\n");
            if (a == std::string::npos || line[a] == '#') continue;
            if (line[a] == '@') {
                std::string body = rstrip(lstrip(line.substr(a + 1)));
                size_t eq = body.find('=');
                std::string key = rstrip(eq == std::string::npos ? body : body.substr(0, eq));
                std::string val = lstrip(eq == std::string::npos ? "" : body.substr(eq + 1));
                bool on = (val == "on" || val == "1" || val == "true");
                if (key == "roundtrip") roundtrip = (eq == std::string::npos) || on;
                else if (key == "reset") mode = Case();
                else if (key == "input")
                    mode.inputType = (val == "vni") ? 1 : (val == "simple1") ? 2 : (val == "simple2") ? 3 : 0;
                else if (key == "detect") mode.detectEnglish = on ? 1 : 0;
                else if (key == "modern") mode.modernOrthography = on ? 1 : 0;
                else if (key == "spell")  mode.checkSpelling = on ? 1 : 0;
                continue;
            }

            size_t tab = line.find('\t');
            size_t arrow = line.find(" => ");
            if (roundtrip || (tab == std::string::npos && arrow == std::string::npos)) {
                skipped++;
                continue;
            }
            Case c = mode;
            c.where = name + ":" + std::to_string(lineNo);
            if (tab != std::string::npos) { c.keys = line.substr(0, tab); c.expected = line.substr(tab + 1); }
            else { c.keys = line.substr(0, arrow); c.expected = line.substr(arrow + 4); }
            c.expected = rstrip(c.expected);
            cases.push_back(c);
        }
    }
    return cases;
}

} // namespace fixtures

#endif // KEY84_TEST_FIXTURES_H
