# CI: bildirim okuyucusunu sinamak icin ornek veritabani uretir.
import sqlite3, sys, time
db = sqlite3.connect(sys.argv[1])
db.executescript("""
create table NotificationHandler(RecordId integer primary key, PrimaryId text);
create table Notification(Id integer primary key, HandlerId integer, Type text, Payload blob, ArrivalTime integer);
insert into NotificationHandler values(1, 'Microsoft.WindowsStore_8wekyb3d8bbwe!App');
""")
now = int((time.time() + 11644473600) * 10**7)
xml = '<toast><visual><binding template="ToastGeneric"><text>Deneme başlığı</text><text>Veritabanından okunan bildirim.</text></binding></visual></toast>'
db.execute("insert into Notification values(1,1,'toast',?,?)", (xml.encode('utf-8'), now))
db.commit()
