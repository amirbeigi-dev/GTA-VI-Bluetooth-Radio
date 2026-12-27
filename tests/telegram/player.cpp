// A stand-in for Telegram Desktop's window: a player bar whose widgets tell screen readers what Telegram's do
// (media_player_widget.cpp, continuous_sliders.h in telegramdesktop/tdesktop). Its real position goes to argv[1].
#include <QAccessibleWidget>
#include <QApplication>
#include <QElapsedTimer>
#include <QFile>
#include <QMouseEvent>
#include <QTimer>
#include <QWidget>
#include <algorithm>
#include <cmath>
#include <functional>

struct Label : QWidget {
    using QWidget::QWidget;
    QString text;
};
struct Slider : QWidget {
    using QWidget::QWidget;
    double value = 0, down = 0;
    bool held = false;
    std::function<void(double)> finished;
    void mousePressEvent(QMouseEvent* e) override { held = true; down = std::clamp(e->pos().x() / double(width()), 0., 1.); }
    void mouseReleaseEvent(QMouseEvent*) override { if (held) { held = false; value = down; if (finished) finished(down); } }
};
struct Reader : QAccessibleWidget {
    explicit Reader(QWidget* w) : QAccessibleWidget(w) {}
    QAccessible::Role role() const override { return dynamic_cast<Slider*>(widget()) ? QAccessible::Slider : QAccessible::StaticText; }
    QString text(QAccessible::Text t) const override
    {
        if (auto* l = dynamic_cast<Label*>(widget())) return t == QAccessible::Name ? l->text : QString();
        const auto* s = static_cast<Slider*>(widget());
        return t == QAccessible::Value ? QString::number(int(std::lround(s->value * 100))) + '%' : QString();
    }
};
QAccessibleInterface* reader(const QString&, QObject* o)
{
    return dynamic_cast<Label*>(o) || dynamic_cast<Slider*>(o) ? new Reader(static_cast<QWidget*>(o)) : nullptr;
}

int main(int argc, char** argv)
{
    QApplication app(argc, argv);
    app.setQuitOnLastWindowClosed(false);
    QAccessible::installFactory(reader);
    const QString out = app.arguments().value(1);
    constexpr double kLength = 200;
    QWidget window;
    window.setWindowTitle("Telegram");
    window.resize(900, 600);
    Slider volume(&window);   // another slider, with no song beside it
    volume.setGeometry(10, 200, 100, 6);
    QWidget body(&window), bar(&body), right(&bar);
    body.setGeometry(100, 30, 800, 570);
    bar.setGeometry(0, 40, 800, 36);
    right.setGeometry(600, 0, 200, 30);
    Label name(&bar), time(&right);
    name.setGeometry(60, 5, 300, 20);
    time.setGeometry(5, 5, 40, 20);
    name.text = QString::fromUtf8("Artist \xE2\x80\x93 Test Song");
    Slider progress(&bar);
    progress.setGeometry(0, 30, 800, 6);
    double at = 20;
    int clicks = 0;
    QElapsedTimer clock;
    clock.start();
    const auto show = [&] {
        progress.value = at / kLength;
        time.text = QString("%1:%2").arg(int(at) / 60, 2, 10, QChar('0')).arg(int(at) % 60, 2, 10, QChar('0'));
    };
    progress.finished = [&](double v) { at = v * kLength; ++clicks; show(); };
    QTimer tick;
    QObject::connect(&tick, &QTimer::timeout, [&] {
        at += clock.restart() / 1000.0;
        show();
        QFile f(out + ".new");
        if (f.open(QIODevice::WriteOnly)) {
            f.write(QByteArray::number(at, 'f', 2) + " " + QByteArray::number(clicks) + "\n");
            f.close();
            QFile::remove(out);
            f.rename(out);
        }
    });
    tick.start(50);
    show();
    window.show();
    return app.exec();
}
