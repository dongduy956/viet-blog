import {
  BookOutlined, CoffeeOutlined, CompassOutlined, HeartOutlined, LaptopOutlined,
  RocketOutlined, SunOutlined, TagOutlined, WalletOutlined,
} from "@ant-design/icons";

export function topicStyle(name: string) {
  if (/đời sống|lifestyle/i.test(name)) return { Icon: SunOutlined, tone: "bg-amber-100 text-amber-800 dark:bg-amber-400/15 dark:text-amber-300" };
  if (/sức khỏe|health/i.test(name)) return { Icon: HeartOutlined, tone: "bg-rose-100 text-rose-700 dark:bg-rose-400/15 dark:text-rose-300" };
  if (/phát triển|growth/i.test(name)) return { Icon: RocketOutlined, tone: "bg-violet-100 text-violet-700 dark:bg-violet-400/15 dark:text-violet-300" };
  if (/công nghệ|technology/i.test(name)) return { Icon: LaptopOutlined, tone: "bg-sky-100 text-sky-800 dark:bg-sky-400/15 dark:text-sky-300" };
  if (/du lịch|travel/i.test(name)) return { Icon: CompassOutlined, tone: "bg-teal-100 text-teal-800 dark:bg-teal-400/15 dark:text-teal-300" };
  if (/ẩm thực|food/i.test(name)) return { Icon: CoffeeOutlined, tone: "bg-orange-100 text-orange-800 dark:bg-orange-400/15 dark:text-orange-300" };
  if (/sách|book/i.test(name)) return { Icon: BookOutlined, tone: "bg-indigo-100 text-indigo-700 dark:bg-indigo-400/15 dark:text-indigo-300" };
  if (/tài chính|finance/i.test(name)) return { Icon: WalletOutlined, tone: "bg-emerald-100 text-emerald-800 dark:bg-emerald-400/15 dark:text-emerald-300" };
  return { Icon: TagOutlined, tone: "bg-(--primary-light) text-primary-ink" };
}
